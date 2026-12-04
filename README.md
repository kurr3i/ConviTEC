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

### Documentación

- [Documentación del proyecto (PDF)](docs/Documentacion_UML_ConviTEC.pdf)
- [Documento de diseño (PDF)](docs/Documentacion_Diseno_ConviTEC.pdf)
- [Carpeta de diagramas UML](docs/diagramas%20UML/)
  - [Sede e interfaz](docs/diagramas%20UML/diagrama1.png)
  - [Lógica y modelo](docs/diagramas%20UML/diagrama2.png)
  - [Mensajería entre sedes](docs/diagramas%20UML/diagrama3.png)
  - [Estructuras, algoritmos y persistencia](docs/diagramas%20UML/diagrama4.png)

---

### Configuración, compilación y ejecución

**Requisitos:** Docker Desktop (solo en la computadora que corre RabbitMQ), .NET 10 SDK y Git. Repositorio: https://github.com/kurr3i/ConviTEC

#### 1. Preparar (una sola vez, en cada computadora)

```powershell
git clone https://github.com/kurr3i/ConviTEC.git
cd ConviTEC
```

#### 2. Levantar RabbitMQ (en una sola computadora)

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

### Ejecución en dos computadoras

Ejemplo: el **PC 1** corre RabbitMQ, Liberia y Alajuela; el **PC 2** corre San José y Limón. Ambos deben estar en la misma red.

**PC 1**

1. Levantar RabbitMQ (paso 2) y ver su IP con `ipconfig` (por ejemplo `192.168.1.10`).
2. Abrir el puerto **5672** en el Firewall de Windows.
3. Arrancar sus sedes con `$env:RABBIT_CLAVE = "TU_CLAVE"` y `--sede liberia` / `--sede alajuela`.

**PC 2**

1. Clonar y compilar (pasos 1 y 3). No necesita Docker.
2. Apuntar al PC 1 con `$env:RABBIT_HOST = "192.168.1.10"`, o con `host` en `config/rabbit.local.json`, o cambiando `rabbitHost` en `config/sede.<sede>.json` (sin subir el cambio).
3. Arrancar sus sedes con `$env:RABBIT_CLAVE = "TU_CLAVE"` y `--sede sanjose` / `--sede limon`.

Para verificar, en el panel de RabbitMQ deben aparecer las colas `sede.LIB`, `sede.ALA`, `sede.SJO` y `sede.LIM`.

### Archivos de entrada y persistencia (JSON)

| Archivo | Contenido |
|---|---|
| `config/sede.<sede>.json` | Configuración de la sede |
| `data/productos.json` | Catálogo inicial |
| `data/existencias.json` | Existencias iniciales por sede |
| `data/grafo.json` | Red de rutas de entrega |
| `data/<sede>/` | Datos que genera cada sede: `productos.json`, `inventario.json`, `pedidos.json`, `recorrido.json`, `salidas.json` |

```json
// config/sede.liberia.json
{ "codigo": "LIB", "nombre": "Liberia", "puerto": 5001, "rabbitHost": "localhost",
  "carpetaDatos": "data/liberia", "sedes": ["LIB", "ALA", "SJO", "LIM"] }

// data/productos.json
[ { "codigo": "P001", "nombre": "Mesa de comedor", "descripcion": "Madera, 6 puestos", "categoria": "Muebles", "precio": 85000 } ]

// data/existencias.json  (sede -> producto -> cantidad)
{ "LIB": { "P001": 10, "P003": 5 }, "ALA": { "P001": 4, "P002": 12 } }

// data/grafo.json  (tiempo en minutos)
[ { "origen": "Liberia (Sede)", "destino": "Cañas", "ruta": "R01", "tiempo": 65 } ]
```

También se acepta `{ "rutas": [ ... ] }` en el grafo. Los nombres se comparan sin el sufijo `(Sede)`, sin tildes y sin mayúsculas. Cada sede crea `data/<sede>/` al iniciar y recupera sus datos al reiniciarse; para empezar de cero se detiene la sede y se borra esa carpeta.

### Estructura jerárquica: árbol AVL

El catálogo de cada sede se guarda en un árbol AVL propio (`ArbolAVL`), con el código del producto en mayúsculas como clave.

- **Consultas rápidas:** buscar, insertar y eliminar cuestan O(log n) incluso en el peor caso.
- **Orden:** el recorrido en orden entrega el catálogo ordenado por código en O(n), sin ordenarlo aparte.
- **Duplicados:** `Insertar` devuelve `false` si el código ya existe.
- **Códigos consecutivos:** al insertar `P001`, `P002`, ... un árbol binario sin balanceo degeneraría en una cadena O(n); el AVL se rebalancea con rotaciones.

**Alternativas:** el árbol rojo-negro también garantiza O(log n) y suele rotar menos, pero el AVL queda más balanceado para las búsquedas y es más simple de implementar y explicar. El árbol B está pensado para reducir accesos a disco y el catálogo vive en memoria. Una tabla hash busca en O(1) en promedio, pero no es jerárquica ni mantiene el orden.

**Costo asumido:** cada nodo guarda su altura y algunas modificaciones requieren rotaciones; se acepta porque predominan las consultas.

### Distribución y rutas

La red de entregas es un grafo no dirigido y ponderado (`GrafoMatriz`) en una matriz de adyacencia. El vehículo sale de la sede; en cada paso se corre Dijkstra desde la ubicación actual, se entrega en el destino pendiente más cercano (todos sus pedidos) y se repite hasta que no queden pendientes alcanzables. Un destino inalcanzable se rechaza con una explicación (por ejemplo, Liberia solo llega a Cañas).

### Problemas comunes

| Síntoma | Solución |
|---|---|
| Error de autenticación | Falta `RABBIT_CLAVE` en esa terminal o no coincide. |
| Connection refused | El contenedor no está corriendo o la IP de `RABBIT_HOST` es incorrecta. |
| No conecta desde el otro PC | El Firewall del PC 1 bloquea el puerto 5672. |
| Pedido rechazado a los 10 s | La otra sede no está corriendo. |
