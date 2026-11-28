using ConviTEC.Estructuras;
using ConviTEC.Servicios;

namespace ConviTEC.Api
{
    public static class SedeEndpoints
    {
        public static void MapSede(this WebApplication app, string codigoSede, string nombreSede,
                                   string[] sedes, InventarioService inventario, InventarioGlobal global,
                                   Func<Task> pedirInventarios)
        {
            // Datos de la sede para el encabezado de la interfaz
            app.MapGet("/api/sede", () => Results.Ok(new { codigo = codigoSede, nombre = nombreSede, sedes }));

            // Estado de la copia que se tiene de cada una de las otras sedes
            app.MapGet("/api/sincronizacion", () =>
            {
                ListaDinamica<object> estados = new();
                foreach (string sede in sedes)
                {
                    if (sede != codigoSede)
                        estados.Agregar(new { sede, actualizado = global.UltimaActualizacion(sede) });
                }
                return Results.Ok(estados.ComoArreglo());
            });

            app.MapPost("/api/sincronizacion", async () =>
            {
                await pedirInventarios();
                return Results.Ok(new { mensaje = "Se pidió el inventario a las otras sedes." });
            });

            // Catálogo con las existencias de cada sede
            app.MapGet("/api/catalogo-global",
                () => Results.Ok(CatalogoGlobal.Construir(inventario, global, codigoSede, sedes)));
        }
    }
}