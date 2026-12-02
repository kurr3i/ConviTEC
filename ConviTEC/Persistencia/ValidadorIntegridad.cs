using ConviTEC.Estructuras;
using ConviTEC.Modelo;
using ConviTEC.Servicios;

namespace ConviTEC.Persistencia
{
    // Revisa el historial leído del disco antes de reconstruir las estructuras.
    // Ante un dato incoherente lanza InvalidDataException y la sede no arranca.
    public static class ValidadorIntegridad
    {
        public static void ValidarPedidos(Pedido[] pedidos, InventarioService inventario)
        {
            // Árbol de ids ya vistos, para detectar repetidos en O(log n)
            ArbolAVL<string, bool> vistos = new();

            foreach (Pedido pedido in pedidos)
            {
                if (pedido == null || string.IsNullOrWhiteSpace(pedido.Id))
                    throw new InvalidDataException("Hay un pedido sin identificador.");

                Exigir(vistos.Insertar(pedido.Id, true), pedido, "está repetido");
                Exigir(Enum.IsDefined(pedido.Estado), pedido, "tiene un estado desconocido");
                Exigir(pedido.Fecha != default, pedido, "no tiene fecha de creación");
                Exigir(pedido.Detalle != null, pedido, "no tiene detalle");

                // Solo los pedidos que llegaron a reservarse deben tener productos y destino
                if (pedido.Estado is EstadoPedido.Reservado or EstadoPedido.Confirmado or EstadoPedido.Entregado)
                {
                    Exigir(!string.IsNullOrWhiteSpace(pedido.Destino), pedido, "no tiene destino");
                    Exigir(pedido.Detalle!.Length > 0, pedido, "no tiene productos");
                    foreach (DetallePedido linea in pedido.Detalle)
                        ValidarLinea(pedido, linea, inventario);
                }

                if (pedido.Estado == EstadoPedido.Entregado)
                {
                    Exigir(pedido.FechaEntrega != null, pedido, "no tiene fecha de entrega");
                    Exigir(pedido.TiempoTraslado > 0, pedido, "no tiene tiempo de traslado");
                }
            }
        }

        private static void ValidarLinea(Pedido pedido, DetallePedido linea, InventarioService inventario)
        {
            Exigir(linea != null, pedido, "tiene una línea vacía");
            Exigir(inventario.ObtenerProducto(linea!.CodigoProducto) != null, pedido,
                   $"usa el producto desconocido '{linea.CodigoProducto}'");
            Exigir(linea.Cantidad > 0, pedido, "tiene una cantidad que no es positiva");
            Exigir(linea.PrecioUnitario >= 0, pedido, "tiene un precio negativo");
            Exigir(!string.IsNullOrWhiteSpace(linea.SedeOrigen), pedido, "tiene una línea sin sede de origen");
        }

        private static void Exigir(bool condicion, Pedido pedido, string problema)
        {
            if (!condicion)
                throw new InvalidDataException($"El pedido {pedido.Id} {problema}.");
        }
    }
}
