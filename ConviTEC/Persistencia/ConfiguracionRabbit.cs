namespace ConviTEC.Persistencia
{
    // Datos de conexión a RabbitMQ. De mayor a menor prioridad:
    //   1. Variables de entorno o argumentos: RABBIT_HOST, RABBIT_USUARIO, RABBIT_CLAVE
    //   2. config/rabbit.local.json (propio de cada computadora, no se sube a Git)
    //   3. El rabbitHost de la configuración de la sede y el usuario "convitec"
    public record ConfiguracionRabbit(string Host, string Usuario, string Clave)
    {
        private class ArchivoLocal
        {
            public string? Host { get; set; }
            public string? Usuario { get; set; }
            public string? Clave { get; set; }
        }

        public static ConfiguracionRabbit Resolver(IConfiguration entorno, string carpetaConfig,
                                                   string hostDeLaSede)
        {
            ArchivoLocal local = Repositorio.Cargar<ArchivoLocal>(
                Path.Combine(carpetaConfig, "rabbit.local.json")) ?? new ArchivoLocal();

            string host = Primero(entorno["RABBIT_HOST"], local.Host, hostDeLaSede);
            string usuario = Primero(entorno["RABBIT_USUARIO"], local.Usuario, "convitec");
            string clave = Primero(entorno["RABBIT_CLAVE"], local.Clave);

            if (clave.Length == 0)
                throw new InvalidDataException(
                    "Falta la clave de RabbitMQ: defina RABBIT_CLAVE o cree config/rabbit.local.json.");

            return new ConfiguracionRabbit(host, usuario, clave);
        }

        // El primer valor que no esté vacío
        private static string Primero(params string?[] valores)
        {
            foreach (string? valor in valores)
            {
                if (!string.IsNullOrWhiteSpace(valor))
                    return valor.Trim();
            }
            return "";
        }
    }
}
