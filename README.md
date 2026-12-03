## Instituto Tecnológico de Costa Rica

## Proyecto 2 - ConviTEC

### Algoritmos y estructuras de datos I (CE1103)

---

#### Estudiantes

- Kevin Hernández Romero 
- Joshua Andrade Pérez 
- Josué Zamora Arce 
- Fabricio Coto Solano

#### Profesor

- Luis Barboza Artavia 

---

### Objetivo General

- Desarrollar en C# un sistema distribuido de inventario y entregas para cuatro sedes, usando estructuras de datos y algoritmos propios.

#### Objetivos Específicos

- Implementar en C# estructuras de datos propias, incluyendo un árbol jerárquico y un grafo ponderado.
- Aplicar Dijkstra en C# para calcular los recorridos de entrega y rechazar destinos inalcanzables.
- Coordinar las reservas entre sedes mediante mensajes y guardar los datos en archivos locales.

### Configuración, compilación y ejecución

**Requisitos:** Docker Desktop, .NET 10 SDK y Git.

#### 1. Preparar (una sola vez)

```powershell
git clone https://github.com/kurr3i/ConviTEC.git
cd ConviTEC
git checkout development
```

#### 2. Levantar RabbitMQ

Elijan una clave y compártanla por chat privado; no se sube al repositorio.

```powershell
docker run -d --name rabbitmq -p 5672:5672 -p 15672:15672 `
  -e RABBITMQ_DEFAULT_USER=convitec -e RABBITMQ_DEFAULT_PASS=TU_CLAVE `
  rabbitmq:3-management
```

El panel web queda en http://localhost:15672. Alternativa: `docker compose up -d` con `RABBIT_CLAVE` definida en un archivo `.env`.

#### 3. Compilar

```powershell
dotnet build
```

#### 4. Arrancar las sedes

Una terminal de PowerShell por sede, desde la raíz del repositorio:

```powershell
$env:RABBIT_CLAVE = "TU_CLAVE"
dotnet run --project ConviTEC -- --sede alajuela
```

Repetir con `sanjose`, `liberia` y `limon`. Para no usar la variable de entorno se puede crear `config/rabbit.local.json` (no se sube a Git); ver `config/rabbit.ejemplo.json`:

```json
{ "host": "192.168.1.10", "usuario": "convitec", "clave": "TU_CLAVE" }
```

#### 5. Abrir en el navegador

| Sede | Puerto | URL |
|---|---|---|
| Liberia | 5001 | http://localhost:5001 |
| Alajuela | 5002 | http://localhost:5002 |
| San José | 5003 | http://localhost:5003 |
| Limón | 5004 | http://localhost:5004 |

#### Dos computadoras

- En la que tiene Docker: abrir el puerto 5672 en el Firewall y ver su IP con `ipconfig`.
- En la otra: poner esa IP en `rabbitHost` del archivo `config/sede.<sede>.json` de sus sedes (sin subir el cambio), o en `RABBIT_HOST` / `config/rabbit.local.json`.

#### Problemas comunes

| Síntoma | Solución |
|---|---|
| Error de autenticación | Falta `RABBIT_CLAVE` en esa terminal o no coincide. |
| Connection refused | El contenedor no está corriendo. |
| Pedido rechazado a los 10 s | La otra sede no está corriendo. |

---

### Distribución y rutas

La red de entregas es un grafo no dirigido y ponderado (`GrafoMatriz`) guardado en una matriz de adyacencia. Cada vértice es una ubicación y cada arista una ruta con su tiempo en minutos. Se carga al iniciar desde `data/grafo.json`:

```json
[ { "origen": "Liberia (Sede)", "destino": "Cañas", "ruta": "R01", "tiempo": 65 } ]
```

También se acepta `{ "rutas": [ ... ] }`. Los nombres se comparan sin el sufijo `(Sede)`, sin tildes y sin mayúsculas, así que `"San José (Sede)"` y `"san jose"` son la misma ubicación.

**Recorrido de entregas.** El vehículo sale de la sede. En cada paso se corre Dijkstra desde la ubicación actual, se elige el destino pendiente más cercano, se entregan todos los pedidos de ese destino y se repite desde ahí. El recorrido termina cuando no quedan pendientes alcanzables, y la siguiente salida vuelve a partir de la sede. El estado del recorrido se guarda en `data/<sede>/recorrido.json`.

Un destino que no se puede alcanzar desde la sede se rechaza con una explicación. Por ejemplo, Guanacaste es un componente aislado: Liberia solo llega a Cañas.

| Endpoint | Descripción |
|---|---|
| `GET /api/destinos` | Puntos de entrega (todos menos la propia sede) |
| `GET /api/entregas/siguiente` | Próximo destino, tiempo, camino y pedidos, sin mover el vehículo |
| `POST /api/entregas/siguiente` | Entrega ese destino y devuelve el tiempo acumulado y si el recorrido terminó |

```mermaid
classDiagram
    class GrafoMatriz {
        -int[,] _matriz
        +AgregarArista(origen, destino, minutos) bool
        +ObtenerIndice(nombre) int
        +ObtenerPeso(i, j) int
        +EsSede(indice) bool
        +Normalizar(nombre)$ string
    }
    class ColaPrioridad~T~ {
        +Encolar(elemento, prioridad)
        +Desencolar() T
    }
    class Dijkstra {
        +Calcular(grafo, origen)$ ResultadoDijkstra
    }
    class ResultadoDijkstra {
        +Distancia(destino) int
        +EsAlcanzable(destino) bool
        +ReconstruirCamino(destino) int[]
    }
    class DistribucionService {
        +ObtenerDestinos() string[]
        +ValidarDestino(destino) ValidacionRuta
        +CalcularSiguiente(pendientes) PropuestaEntrega
        +EntregarSiguiente(pendientes) ResultadoEntrega
        +ObtenerEstado() EstadoRecorrido
        +RestaurarEstado(estado)
    }
    class Repositorio {
        +CargarGrafo(ruta)$ GrafoMatriz
        +GuardarRecorrido(ruta, estado)$
        +CargarRecorrido(ruta)$ EstadoRecorrido
    }
    Dijkstra ..> GrafoMatriz : usa
    Dijkstra ..> ColaPrioridad : usa
    Dijkstra --> ResultadoDijkstra : crea
    DistribucionService --> GrafoMatriz
    DistribucionService ..> Dijkstra : usa
    Repositorio ..> GrafoMatriz : crea
    PedidoService ..> DistribucionService : ValidarDestino
```
