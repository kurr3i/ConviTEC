using ConviTEC.Servicios;

namespace ConviTEC.Api
{
    public static class VentaEndpoints
    {
        private const int LimitePorDefecto = 5;
        private const int LimiteMaximo = 50;

        public static void MapVentas(this WebApplication app, IConsultaVentas ventas)
        {
            // Historial de ventas de la sede
            app.MapGet("/api/ventas", () => Results.Ok(ventas.ObtenerHistorial()));

            // Producto estrella, más vendidos y peores pedidos: /api/estadisticas?limite=10
            app.MapGet("/api/estadisticas", (string? limite) =>
            {
                // Se recibe como texto para responder con un mensaje claro si no es un número
                int cantidad = LimitePorDefecto;
                if (limite != null &&
                    (!int.TryParse(limite, out cantidad) || cantidad < 1 || cantidad > LimiteMaximo))
                {
                    return Results.BadRequest(new
                    {
                        mensaje = $"El límite debe ser un número entre 1 y {LimiteMaximo}."
                    });
                }

                return Results.Ok(new
                {
                    productoEstrella = ventas.ObtenerProductoEstrella(),
                    masVendidos = ventas.ObtenerMasVendidos(cantidad),
                    peoresPedidos = ventas.ObtenerPeoresPedidos(cantidad)
                });
            });
        }
    }
}
