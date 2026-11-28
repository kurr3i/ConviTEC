using System.Text.Json;
using ConviTEC.Estructuras;
using ConviTEC.Modelo;
using ConviTEC.Servicios;

namespace ConviTEC.Persistencia
{
    // Carga el catálogo y las existencias de la sede desde sus propios archivos.
    // La primera vez los crea a partir de los datos iniciales de la carpeta data.
    public static class DatosSede
    {
        public static void Cargar(InventarioService inventario, string carpetaIniciales,
                                  string carpetaSede, string codigoSede)
        {
            string rutaProductos = Path.Combine(carpetaSede, "productos.json");
            if (!File.Exists(rutaProductos))
            {
                Producto[] iniciales = Leer<Producto[]>(Path.Combine(carpetaIniciales, "productos.json"));
                Repositorio.Guardar(rutaProductos, iniciales);
            }

            foreach (Producto producto in Leer<Producto[]>(rutaProductos))
                inventario.RegistrarProducto(producto);

            string rutaInventario = Path.Combine(carpetaSede, "inventario.json");
            if (!File.Exists(rutaInventario))
            {
                string rutaIniciales = Path.Combine(carpetaIniciales, "existencias.json");
                var iniciales = new EstadoInventario { Items = ExistenciasIniciales(rutaIniciales, codigoSede) };
                Repositorio.Guardar(rutaInventario, iniciales);
            }

            inventario.Restaurar(Leer<EstadoInventario>(rutaInventario));
            inventario.AlCambiar = estado => Repositorio.Guardar(rutaInventario, estado);
        }

        private static T Leer<T>(string ruta) where T : class
        {
            return Repositorio.Cargar<T>(ruta)
                   ?? throw new InvalidDataException($"No se encontró el archivo {ruta}.");
        }

        // Convierte { "ALA": { "P001": 4 } } en los items de la sede indicada
        private static ItemInventario[] ExistenciasIniciales(string ruta, string codigoSede)
        {
            JsonElement raiz = Leer<JsonDocument>(ruta).RootElement;
            if (!raiz.TryGetProperty(codigoSede, out JsonElement sede))
                throw new InvalidDataException($"{ruta} no tiene existencias para la sede {codigoSede}.");

            ListaDinamica<ItemInventario> items = new();
            foreach (JsonProperty producto in sede.EnumerateObject())
                items.Agregar(new ItemInventario { Codigo = producto.Name, Total = producto.Value.GetInt32() });
            return items.ComoArreglo();
        }
    }
}
