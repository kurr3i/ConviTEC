using System.Text.Json;
using ConviTEC.Estructuras;
using ConviTEC.Api;
using ConviTEC.Mensajeria;
using ConviTEC.Modelo;
using ConviTEC.Persistencia;
using ConviTEC.Servicios;

namespace ConviTEC
{
    // Punto de entrada de una sede de ConviTEC.
    // Ejecución: dotnet run --project ConviTEC -- --sede liberia
    internal class Program
    {
        static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Configuración de la sede

            string sede = builder.Configuration["sede"] ?? "liberia";
            string raiz = BuscarRaiz();
            string rutaConfig = Path.Combine(raiz, "config", $"sede.{sede}.json");

            if (!File.Exists(rutaConfig))
            {
                Console.Error.WriteLine($"No se encontró la configuración de la sede: {rutaConfig}");
                return;
            }

            // Cargar la configuración de la sede desde el archivo JSON
            using var config = JsonDocument.Parse(File.ReadAllText(rutaConfig));
            int puerto = config.RootElement.GetProperty("puerto").GetInt32();
            builder.WebHost.UseUrls($"http://0.0.0.0:{puerto}");

            // Cargar la configuración de la sede
            string codigoSede = config.RootElement.GetProperty("codigo").GetString()!;
            string rabbitHost = config.RootElement.GetProperty("rabbitHost").GetString()!;

            // Lista de sedes desde el config: "sedes": ["LIB", "ALA", "SJO", "LIM"]
            var elementosSedes = config.RootElement.GetProperty("sedes");
            string[] sedes = new string[elementosSedes.GetArrayLength()];

            int indice = 0;
            foreach (var elemento in elementosSedes.EnumerateArray())
                sedes[indice++] = elemento.GetString()!;

            // Carpeta de datos de la sede
            string nombreSede = config.RootElement.GetProperty("nombre").GetString()!;
            string carpetaDatos = Path.Combine(raiz, config.RootElement.GetProperty("carpetaDatos").GetString()!);
            Directory.CreateDirectory(carpetaDatos);

            // Red de distribución y estado del recorrido
            DistribucionService distribucion;
            string rutaRecorrido = Path.Combine(carpetaDatos, "recorrido.json");
            try
            {
                GrafoMatriz grafo = Repositorio.CargarGrafo(Path.Combine(raiz, "data", "grafo.json"));
                distribucion = new DistribucionService(grafo, nombreSede);
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ArgumentException)
            {
                Console.Error.WriteLine($"No se pudo cargar la red de distribución: {ex.Message}");
                return;
            }

            try
            {
                EstadoRecorrido? estado = Repositorio.CargarRecorrido(rutaRecorrido);
                if (estado != null)
                    distribucion.RestaurarEstado(estado);
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is ArgumentException)
            {
                Console.Error.WriteLine($"[Distribución] {ex.Message} El recorrido empieza desde la sede.");
            }

            // Conexión a RabbitMQ: entorno, archivo local o configuración de la sede
            ConfiguracionRabbit rabbit;
            try
            {
                rabbit = ConfiguracionRabbit.Resolver(builder.Configuration, Path.Combine(raiz, "config"), rabbitHost);
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException)
            {
                Console.Error.WriteLine(ex.Message);
                return;
            }

            // Inicializar el bus de mensajes (RabbitMQ)
            await using var bus = new BusSedes(codigoSede, sedes, rabbit.Host, rabbit.Usuario, rabbit.Clave);
            
            
            // Inventario de la sede y copia del inventario de las demás
            var inventario = new InventarioService();
            try
            {
                DatosSede.Cargar(inventario, Path.Combine(raiz, "data"), carpetaDatos, codigoSede);
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ArgumentException)
            {
                Console.Error.WriteLine($"No se pudieron cargar los datos de la sede: {ex.Message}");
                return;
            }
            var inventarioGlobal = new InventarioGlobal();

            // Avisa a las otras sedes cómo quedó el inventario de esta
            Func<Task> sincronizarInventario =
                () => ManejadoresInventario.PublicarInventarioAsync(bus, inventario, codigoSede, sedes);

            // Reservar, confirmar, liberar y sincronizar: se registran ANTES de IniciarAsync
            ManejadoresInventario.Registrar(bus, inventario, inventarioGlobal, codigoSede, sedes);


            // Suscribir un manejador para el tipo de mensaje Ping (solo para pruebas)
            bus.Suscribir(TipoMensaje.Ping, mensaje =>
            {
                Console.WriteLine($"[{codigoSede}] Ping de {mensaje.Origen}: {mensaje.ObtenerContenido<string>()}");
                return Task.CompletedTask;
            });
            
            await bus.IniciarAsync();
            // Presentarse: las otras sedes guardan este inventario (y las que arranquen después
            // recibirán el suyo cuando esta sede ya esté escuchando)
            await sincronizarInventario();
            // Pedir el de las demás: la copia global vive en memoria y se pierde al reiniciar
            Func<Task> pedirInventarios =
                () => ManejadoresInventario.PedirInventariosAsync(bus, codigoSede, sedes);
            await pedirInventarios();


            // Pedidos: las solicitudes esperan la respuesta hasta 10 segundos
            var pedidos = new PedidoService(inventario, distribucion, inventarioGlobal, codigoSede,
                solicitar: mensaje => bus.SolicitarAsync(mensaje, TimeSpan.FromSeconds(10)),
                enviar: bus.EnviarAsync,
                alCambiarInventario: sincronizarInventario);

            // Historial de pedidos: se recupera y desde aquí cada cambio se guarda
            string rutaPedidos = Path.Combine(carpetaDatos, "pedidos.json");
            try
            {
                Pedido[] guardados = Repositorio.Cargar<Pedido[]>(rutaPedidos) ?? [];
                ValidadorIntegridad.ValidarPedidos(guardados, inventario);
                pedidos.Restaurar(guardados);
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException)
            {
                // No se continúa: guardar encima borraría el historial
                Console.Error.WriteLine($"No se pudo recuperar el historial de pedidos: {ex.Message}");
                return;
            }
            pedidos.AlCambiar = historial => Repositorio.Guardar(rutaPedidos, historial);

            try
            {
                await pedidos.RecuperarAsync(sedes);
            }
            catch (InvalidDataException ex)
            {
                Console.Error.WriteLine($"Los datos guardados no son consistentes: {ex.Message}");
                return;
            }

            var app = builder.Build();

            // Frontend estático (wwwroot)
            app.UseDefaultFiles();
            app.UseStaticFiles();

            // Endpoints REST
            app.MapGet("/api/estado", () => Results.Ok(new { sede, puerto }));

            app.MapPost("/api/ping/{destino}", async (string destino) =>
            {
                var mensaje = Mensaje.Crear(TipoMensaje.Ping, codigoSede, destino, $"hola desde {codigoSede}");
                await bus.EnviarAsync(mensaje);
                return Results.Ok(new { enviado = true, destino });
            });

            // catálogo e inventario  -> /api/catalogo, /api/inventario, /api/inventario/agregar
            app.MapInventario(inventario, sincronizarInventario);
            // pedidos                -> /api/pedidos, /api/pedidos/pendientes
            app.MapPedidos(pedidos);
            // sede y catálogo global -> /api/sede, /api/catalogo-global
            app.MapSede(codigoSede, nombreSede, sedes, inventario, inventarioGlobal, pedirInventarios);
            // ventas y estadísticas  -> /api/ventas, /api/estadisticas
            app.MapVentas(new EstadisticasService(pedidos.ObtenerPedidos, codigoSede));

            

            // Distribución
            app.MapGet("/api/destinos", () => Results.Ok(distribucion.ObtenerDestinos()));

            // Salidas de las 11:00 a. m. y las 3:00 p. m.
            var salidas = new SalidasService();
            string rutaSalidas = Path.Combine(carpetaDatos, "salidas.json");
            try
            {
                salidas.RestaurarEstado(Repositorio.Cargar<EstadoSalidas>(rutaSalidas) ?? new EstadoSalidas());
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException)
            {
                Console.Error.WriteLine($"[Salidas] {ex.Message} Se usa el horario normal.");
            }

            MapearEntregas(app, distribucion, rutaRecorrido, salidas, rutaSalidas,
                obtenerPendientes: pedidos.ObtenerPendientesParaEntrega,
                marcarEntregados: pedidos.MarcarEntregados);

            await app.RunAsync();
        }

        // DistribucionService no conoce los pedidos: los recibe de afuera y devuelve
        // cuáles se entregaron, así no queda una dependencia circular con PedidoService
        private static void MapearEntregas(WebApplication app, DistribucionService distribucion, string rutaRecorrido,
            SalidasService salidas, string rutaSalidas, Func<EntregaPendiente[]> obtenerPendientes, Action<string[], int> marcarEntregados)
        {
            // Evita que dos solicitudes muevan el vehículo al mismo tiempo
            object bloqueo = new();

            app.MapGet("/api/salidas", () =>
            {
                lock (bloqueo)
                {
                    EntregaPendiente[] todos = obtenerPendientes();
                    int listos = salidas.Filtrar(todos).Length;
                    return Results.Ok(new { proxima = salidas.ProximaSalida(), enCurso = salidas.EnCurso,
                                            listos, enEspera = todos.Length - listos });
                }
            });

            app.MapPost("/api/salidas/simular", () =>
            {
                lock (bloqueo)
                {
                    if (!salidas.Simular())
                        return Results.Conflict(new { mensaje = "Ya hay una salida en ruta." });
                    Repositorio.Guardar(rutaSalidas, salidas.ObtenerEstado());
                    return Results.Ok(new { mensaje = "Salida iniciada con los pedidos confirmados." });
                }
            });

            app.MapGet("/api/entregas/siguiente", () =>
            {
                PropuestaEntrega? propuesta;
                lock (bloqueo)
                    propuesta = distribucion.CalcularSiguiente(salidas.Filtrar(obtenerPendientes()));

                if (propuesta == null)
                    return Results.Ok(new { destino = (string?)null, mensaje = "No hay entregas en esta salida. Los pedidos nuevos esperan la siguiente." });
                return Results.Ok(propuesta);
            });

            app.MapPost("/api/entregas/siguiente", () =>
            {
                ResultadoEntrega? resultado;
                lock (bloqueo)
                {
                    DateTime corte = salidas.Corte;
                    resultado = distribucion.EntregarSiguiente(salidas.Filtrar(obtenerPendientes()));
                    if (resultado != null)
                    {
                        salidas.RegistrarEntrega(corte, resultado.Finalizado);
                        Repositorio.Guardar(rutaSalidas, salidas.ObtenerEstado());
                        marcarEntregados(resultado.PedidosEntregados, resultado.TiempoTotal);
                        Repositorio.GuardarRecorrido(rutaRecorrido, distribucion.ObtenerEstado());
                    }
                }

                if (resultado == null)
                    return Results.Conflict(new { mensaje = "No hay entregas pendientes alcanzables." });
                return Results.Ok(resultado);
            });
        }


        // Busca hacia arriba la carpeta raíz del repositorio (la que contiene "config")
        private static string BuscarRaiz()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "config")))
                    return dir.FullName;
                dir = dir.Parent;
            }
            return Directory.GetCurrentDirectory();
        }
    }
}
