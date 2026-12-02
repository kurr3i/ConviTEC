using ConviTEC.Algoritmos;
using ConviTEC.Estructuras;
using ConviTEC.Modelo;

namespace ConviTEC.Servicios
{
    // Ventas y estadísticas de la sede. Una venta es un pedido entregado, así que se calculan
    // a partir del historial de pedidos (que ya se guarda en disco) sin duplicar datos.
    public class EstadisticasService : IConsultaVentas
    {
        private readonly Func<Pedido[]> _pedidos;
        private readonly string _codigoSede;

        public EstadisticasService(Func<Pedido[]> pedidos, string codigoSede)
        {
            _pedidos = pedidos ?? throw new ArgumentNullException(nameof(pedidos));
            _codigoSede = codigoSede;
        }

        public VentaResumen[] ObtenerHistorial()
        {
            ListaDinamica<VentaResumen> ventas = new();
            foreach (Pedido pedido in Entregados())
                ventas.Agregar(CrearVenta(pedido));

            VentaResumen[] resultado = ventas.ComoArreglo();
            MergeSort.Ordenar(resultado, (a, b) => b.Fecha.CompareTo(a.Fecha));
            return resultado;
        }

        // El de mayores ingresos. Null si no hay ventas
        public ProductoVendido? ObtenerProductoEstrella()
        {
            ProductoVendido[] productos = AcumularPorProducto();
            MergeSort.Ordenar(productos, (a, b) => b.Ingresos.CompareTo(a.Ingresos));
            return productos.Length == 0 ? null : productos[0];
        }

        // Por unidades; si empatan, primero el de más ingresos
        public ProductoVendido[] ObtenerMasVendidos(int limite)
        {
            ProductoVendido[] productos = AcumularPorProducto();
            MergeSort.Ordenar(productos, (a, b) => a.Unidades != b.Unidades
                ? b.Unidades.CompareTo(a.Unidades)
                : b.Ingresos.CompareTo(a.Ingresos));
            return Primeros(productos, limite);
        }

        public PedidoRendimiento[] ObtenerPeoresPedidos(int limite)
        {
            ListaDinamica<PedidoRendimiento> rendimientos = new();
            foreach (Pedido pedido in Entregados())
            {
                if (pedido.TiempoTraslado <= 0)     // evita dividir entre cero
                    continue;
                rendimientos.Agregar(new PedidoRendimiento(pedido.Id, pedido.Monto, pedido.TiempoTraslado,
                                                           pedido.Monto / pedido.TiempoTraslado));
            }

            PedidoRendimiento[] resultado = rendimientos.ComoArreglo();
            MergeSort.Ordenar(resultado, (a, b) => a.Rendimiento.CompareTo(b.Rendimiento));
            return Primeros(resultado, limite);
        }

        private Pedido[] Entregados()
        {
            ListaDinamica<Pedido> entregados = new();
            foreach (Pedido pedido in _pedidos())
            {
                if (pedido.Estado == EstadoPedido.Entregado)
                    entregados.Agregar(pedido);
            }
            return entregados.ComoArreglo();
        }

        private VentaResumen CrearVenta(Pedido pedido)
        {
            LineaVenta[] lineas = new LineaVenta[pedido.Detalle.Length];
            for (int i = 0; i < lineas.Length; i++)
            {
                DetallePedido d = pedido.Detalle[i];
                lineas[i] = new LineaVenta(d.CodigoProducto, d.Nombre, d.Cantidad, d.PrecioUnitario);
            }
            return new VentaResumen($"V-{pedido.Id}", pedido.Id, pedido.FechaEntrega ?? pedido.Fecha,
                                    _codigoSede, lineas, pedido.Monto);
        }

        private ProductoVendido[] AcumularPorProducto()
        {
            TablaHash<string, ProductoVendido> acumulados = new();
            foreach (Pedido pedido in Entregados())
            {
                foreach (DetallePedido linea in pedido.Detalle)
                {
                    string clave = linea.CodigoProducto.ToUpperInvariant();
                    if (acumulados.IntentarObtener(clave, out ProductoVendido previo))
                        acumulados.Actualizar(clave, previo with
                        {
                            Unidades = previo.Unidades + linea.Cantidad,
                            Ingresos = previo.Ingresos + linea.Subtotal
                        });
                    else
                        acumulados.Insertar(clave, new ProductoVendido(linea.CodigoProducto, linea.Nombre,
                                                                       linea.Cantidad, linea.Subtotal));
                }
            }
            return acumulados.Valores();
        }

        private static T[] Primeros<T>(T[] arreglo, int limite)
        {
            T[] resultado = new T[Math.Clamp(limite, 0, arreglo.Length)];
            for (int i = 0; i < resultado.Length; i++)
                resultado[i] = arreglo[i];
            return resultado;
        }
    }
}
