using System.Text.Json.Serialization;

namespace ConviTEC.Modelo
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum EstadoReserva { Activa, Confirmada, Liberada }

    public class Reserva
    {
        public string IdPedido { get; set; } = "";
        public ItemCantidad[] Items { get; set; } = [];
        public EstadoReserva Estado { get; set; }
    }

    // Lo que se guarda en inventario.json: existencias y reservas van juntas
    // para que un cierre a medias no deje un archivo actualizado y el otro no
    public class EstadoInventario
    {
        public ItemInventario[] Items { get; set; } = [];
        public Reserva[] Reservas { get; set; } = [];
    }
}
