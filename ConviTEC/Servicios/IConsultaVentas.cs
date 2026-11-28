namespace ConviTEC.Servicios
{
    // Lo que la API necesita saber de las ventas de ESTA sede.
    // EstadisticasService debe implementar esta interfaz.
    public interface IConsultaVentas
    {
        // Ventas registradas, la más reciente primero
        VentaResumen[] ObtenerHistorial();

        // Null si todavía no hay ventas
        ProductoVendido? ObtenerProductoEstrella();

        // Ordenados por unidades vendidas, de mayor a menor
        ProductoVendido[] ObtenerMasVendidos(int limite);

        // Ordenados por rendimiento, de menor a mayor
        PedidoRendimiento[] ObtenerPeoresPedidos(int limite);
    }

    public record LineaVenta(string CodigoProducto, string Nombre, int Cantidad, decimal PrecioUnitario)
    {
        public decimal Subtotal => Cantidad * PrecioUnitario;
    }

    public record VentaResumen(string Id, string PedidoId, DateTime Fecha, string Sede,
                               LineaVenta[] Detalle, decimal Monto);

    public record ProductoVendido(string CodigoProducto, string Nombre, int Unidades, decimal Ingresos);

    // Rendimiento = monto de la venta / minutos de traslado
    public record PedidoRendimiento(string PedidoId, decimal Monto, int TiempoTraslado, decimal Rendimiento);

    // Provisional: responde vacío hasta que exista EstadisticasService
    public class SinVentas : IConsultaVentas
    {
        public VentaResumen[] ObtenerHistorial() => [];
        public ProductoVendido? ObtenerProductoEstrella() => null;
        public ProductoVendido[] ObtenerMasVendidos(int limite) => [];
        public PedidoRendimiento[] ObtenerPeoresPedidos(int limite) => [];
    }
}
