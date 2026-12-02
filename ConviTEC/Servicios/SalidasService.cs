using ConviTEC.Estructuras;

namespace ConviTEC.Servicios
{
    // Cada sede hace dos salidas diarias. Un pedido viaja en la primera salida posterior a su
    // creación; los que llegan con el vehículo en ruta esperan la siguiente.
    public class SalidasService
    {
        private static readonly TimeSpan[] Horas = { new(11, 0, 0), new(15, 0, 0) };

        // Hora de Costa Rica: UTC-6 todo el año (no usa horario de verano)
        private static readonly TimeSpan Zona = TimeSpan.FromHours(-6);

        private readonly Func<DateTime> _ahoraUtc;
        private DateTime? _simulada;    // última salida adelantada a mano (para demostraciones)
        private DateTime? _enCurso;     // corte de la salida que está en ruta

        public SalidasService(Func<DateTime>? ahoraUtc = null)
        {
            _ahoraUtc = ahoraUtc ?? (() => DateTime.UtcNow);
        }

        public bool EnCurso => _enCurso != null;

        // Entran en la salida los pedidos creados hasta este momento (UTC)
        public DateTime Corte
        {
            get
            {
                if (_enCurso != null)
                    return _enCurso.Value;

                DateTime ahora = _ahoraUtc();
                DateTime hoy = (ahora + Zona).Date;

                // Si hoy todavía no ha salido ninguna, vale la última de ayer
                DateTime programada = hoy.AddDays(-1) + Horas[Horas.Length - 1] - Zona;
                foreach (TimeSpan hora in Horas)
                {
                    DateTime salida = hoy + hora - Zona;
                    if (salida <= ahora)
                        programada = salida;
                }
                programada = DateTime.SpecifyKind(programada, DateTimeKind.Utc);

                return _simulada > programada ? _simulada.Value : programada;
            }
        }

        public DateTime ProximaSalida()
        {
            DateTime ahora = _ahoraUtc();
            DateTime hoy = (ahora + Zona).Date;
            DateTime proxima = hoy.AddDays(1) + Horas[0] - Zona;

            // Se recorre de la más tarde a la más temprana para quedarse con la primera que falta
            for (int i = Horas.Length - 1; i >= 0; i--)
            {
                DateTime salida = hoy + Horas[i] - Zona;
                if (salida > ahora)
                    proxima = salida;
            }
            return DateTime.SpecifyKind(proxima, DateTimeKind.Utc);
        }

        // Los pedidos que viajan en la salida actual
        public EntregaPendiente[] Filtrar(EntregaPendiente[] pendientes)
        {
            DateTime corte = Corte;
            ListaDinamica<EntregaPendiente> incluidos = new();
            foreach (EntregaPendiente pendiente in pendientes)
            {
                if (pendiente.Fecha <= corte)
                    incluidos.Agregar(pendiente);
            }
            return incluidos.ComoArreglo();
        }

        // Adelanta una salida. False si ya hay una en ruta
        public bool Simular()
        {
            if (EnCurso)
                return false;
            _simulada = _ahoraUtc();
            return true;
        }

        // Tras cada entrega: mientras el recorrido siga, el corte queda fijo
        public void RegistrarEntrega(DateTime corte, bool finalizado)
        {
            _enCurso = finalizado ? null : corte;
        }

        public EstadoSalidas ObtenerEstado() => new() { Simulada = _simulada, EnCurso = _enCurso };

        public void RestaurarEstado(EstadoSalidas estado)
        {
            _simulada = estado.Simulada;
            _enCurso = estado.EnCurso;
        }
    }

    // Lo que se guarda en data/<sede>/salidas.json
    public class EstadoSalidas
    {
        public DateTime? Simulada { get; set; }
        public DateTime? EnCurso { get; set; }
    }
}
