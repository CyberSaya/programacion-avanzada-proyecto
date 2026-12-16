# Media Hub · Proyecto final de Programación Avanzada en Web (SC-701)

**Grupo 7:** Nicole Gutierrez · Keilyn Zamora · Juan Diego Oporta · Kevin Calvo — Universidad Fidélitas

Dashboard web que consume **12 APIs** de media (GIFs, memes, fotos, libros, noticias, videos, arte, chistes, música y clima), incluida una fuente **RSS/XML** (no JSON). Muestra todo en contenedores por fuente con **filtros avanzados**, guarda **favoritos por usuario en SQL Server** y permite **descargar y subir archivos JSON** en el formato común v1.0 acordado entre los grupos. El **elemento sorpresa** es el **Modo Mood**.

Está construido sobre la arquitectura de la Tarea #2 (Web → API → DataAccess, con Models y Architecture).

---

## 1. Cómo correrlo

**Requisitos:** Visual Studio 2022 (17.10 o superior), .NET 8 SDK, SQL Server Express (`localhost\SQLEXPRESS`) y el certificado HTTPS de desarrollo (`dotnet dev-certs https --trust`).

1. **Restaurar paquetes:** abrir `PAW.sln` y compilar (`Ctrl+Shift+B`). Se descargan EF Core 8 e Identity.
2. **API keys** (gratis, 2 minutos cada una). Sin ellas el resto funciona y esas fuentes muestran el aviso "Sin API key".
   - GIPHY: https://developers.giphy.com → Dashboard → Create an API Key → elegir **API** (no SDK).
   - Pixabay: https://pixabay.com/api/docs/ → crear cuenta → la key aparece en esa misma página, en la sección "Parameters".
   - *Pexels se reemplazó por Pixabay porque en noviembre 2026 Pexels pausó la entrega de keys nuevas. NASA APOD se reemplazó por la NASA Image Library (sin key) porque devolvía el logo de la NASA en lugar de las fotos. El Art Institute of Chicago se reemplazó por el Cleveland Museum of Art (sin key, obras CC0) porque bloqueaba sus imágenes.*

   Se guardan con **User Secrets** para que no queden en el repo (regla 6 del contrato):
   ```bash
   cd PAW.API
   dotnet user-secrets set "ApiKeys:Giphy"  "SU_KEY"
   dotnet user-secrets set "ApiKeys:Pixabay" "SU_KEY"
   ```
   En Visual Studio también sirve: clic derecho en PAW.API → *Manage User Secrets*.
3. **Base de datos (migración):**
   ```bash
   dotnet tool install --global dotnet-ef --version 8.*     # una sola vez
   dotnet ef migrations add InicialDashboard -p PAW.DataAccess -s PAW.DataAccess -c DashboardDbContext -o Dashboard/Migrations
   ```
   Se corre desde la terminal de Visual Studio (View → Terminal), parado en la carpeta donde está `PAW.sln`. No uses la *Package Manager Console*: `Add-Migration` necesita el paquete `Microsoft.EntityFrameworkCore.Tools`, que el proyecto no incluye.

   No hace falta correr `Update-Database`: **PAW.API aplica las migraciones al arrancar** y crea el procedimiento almacenado. Si todavía no existe la migración, crea la base con `EnsureCreated` como respaldo.
4. **Ejecutar API y Web juntos:** en la barra de Visual Studio elegir el perfil **"Media Hub (API + Web)"** (archivo `PAW.slnLaunch`). La otra opción es clic derecho en la solución → *Configure Startup Projects* → *Multiple*: PAW.API y PAW.Web en *Start*.
   - API: https://localhost:7038/swagger
   - Web: https://localhost:7076
5. **Pruebas:** `dotnet test` (30 pruebas del formato JSON, del validador y de los moods). Para probar la API a mano está `PAW.API/PAW.API.http` (botón *Send request* en Visual Studio).

> **Llave interna Web ↔ API:** `InternalApi:Key` debe ser **igual** en `PAW.API/appsettings.json` y en `PAW.Web/appsettings.json`. Ya viene con una llave de desarrollo; si se cambia en uno, hay que cambiarla en el otro.
>
> Si la API usa otro puerto, se cambia `Api:BaseUrl` en `PAW.Web/appsettings.json`. Si SQL Server tiene otro nombre, se cambia `ConnectionStrings:DashboardDb` en los `appsettings.json` de **PAW.API y PAW.Web**.

---

6. **Primer ingreso como administrador:** al arrancar, PAW.Web crea los roles (Admin, Editor, Lector) y un usuario administrador con los datos de `AdminSeed` en `PAW.Web/appsettings.Development.json` (por defecto `admin@mediahub.local` / `Admin2026`). Para no dejar la contraseña en el repo, se puede mover a User Secrets del Web:
   ```bash
   cd PAW.Web
   dotnet user-secrets set "AdminSeed:Email" "admin@mediahub.local"
   dotnet user-secrets set "AdminSeed:Password" "OtraClave2026"
   ```
   y borrar el bloque `AdminSeed` del json. Si la cuenta ya existe, solo se le agrega el rol Admin (no se cambia su contraseña).

---

## 2. Arquitectura

```
Navegador ──fetch──▶ PAW.Web (MVC + Identity) ──RestProvider──▶ PAW.API ──HttpClientFactory──▶ 12 APIs externas
                          │                                        │
                          └──── Identity (login) ───┐              ├── IMemoryCache (10 min)
                                                    ▼              ▼
                                         SQL Server: PawDashboardDB (AspNet* + Favorites + sp_GetFavoriteStats)
```

| Proyecto | Qué hace |
|---|---|
| **PAW.Models** | `Exchange/DashboardExport.cs` (clases del Anexo B), entidad `Favorite`, DTOs, `MoodCatalog`. |
| **PAW.Architecture** | `RestProvider` de la base y `DashboardExportValidator`, que valida el formato común con las reglas del Anexo A. |
| **PAW.DataAccess** | `DashboardDbContext` (code-first + Identity + Fluent API), `FavoriteRepository`, procedimiento almacenado. La Tarea #2 (`ProductDbContext`) queda intacta. |
| **PAW.API** | Los 10 conectores, `ContentService` (caché, paralelo, Modo Mood), `ExchangeService` (import/export/CSV), controladores y minimal APIs, manejo de excepciones. |
| **PAW.Web** | Login, dashboard, favoritos e importación. Vistas Razor y JavaScript. |
| **PAW.Tests** | Pruebas xUnit del contrato JSON. |

---

## 3. Las 12 APIs

| # | Fuente (`id`) | Categoría | mediaType | Key |
|---|---|---|---|---|
| 1 | GIPHY (`giphy`) | gifs | gif | Sí, gratis |
| 2 | Meme API / Reddit (`meme-api`) | memes | image | No |
| 3 | NASA Image Library (`nasa-images`) | ciencia | image | No |
| 4 | Open Library (`open-library`) | libros | text | No |
| 5 | Spaceflight News (`spaceflight-news`) | noticias | text | No |
| 6 | Hacker News / Algolia (`hacker-news`) | tecnologia | text | No |
| 7 | Pixabay Videos (`pixabay-videos`) | videos | video | Sí, gratis |
| 8 | Cleveland Museum of Art (`cleveland-art`) | imagenes | image | No |
| 9 | JokeAPI en español (`jokeapi`) | entretenimiento | text | No |
| 10 | iTunes Search (`itunes`) | musica | audio (preview 30 s) | No |
| 11 | Open-Meteo (`open-meteo`) · *lector de Keilyn* | clima | text | No |
| 12 | BBC Mundo (`bbc-mundo`) · *lector de Keilyn* | noticias | text · **RSS/XML** | No |

**Requisito de leer algo que no sea JSON:** lo cubre BBC Mundo, que se lee como RSS (XML) con `XDocument` y `DtdProcessing.Prohibit` (protección contra XML malicioso). Las fuentes 11 y 12 son lectores de Keilyn (`PAW.Architecture/Readers`, PR #1); entran al dashboard a través del adaptador `ReaderContentSource`, sin modificar su código, y además tienen su propia página **Fuentes** (`/Source`).

Entre todas cubren los 5 `mediaType` del contrato (text, image, gif, video y audio). El widget de tipo de cambio de Hacienda de la Tarea #2 se mantiene como extra.

**Agregar una API nueva** es crear una clase que herede de `ContentSourceBase`, implementar `FetchAsync` y registrarla en `PAW.API/Program.cs`. Nada más cambia.

---

## 4. Requisitos del enunciado (Trabajo Final) y dónde está cada uno

| Requisito del enunciado | Implementación |
|---|---|
| Software escalable que lee múltiples fuentes (JSON, XML, HTML) | 12 fuentes fijas (`PAW.API/Sources/Connectors`, patrón Strategy) + lectores de Keilyn (`PAW.Architecture/Readers`, Template Method) + fuentes RSS que agrega el Admin. BBC Mundo y las fuentes del Admin son RSS/XML. |
| 1. Seguridad (Login / Password) | ASP.NET Identity (`AccountController`): registro, login, logout y bloqueo tras varios intentos fallidos. |
| 2. Landing Page | `Views/Home/Index.cshtml`: es la raíz del sitio (`/`) para todos los visitantes. |
| Guardar el item en la base de datos | Favoritos por usuario en la tabla `Favorites` (SQL Server). |
| Solo usuarios autorizados pueden guardar | Roles **Admin / Editor / Lector**. Las cuentas nuevas entran como Lector (solo lectura). Guardar, quitar e importar exigen la política `PuedeModificar` (Admin o Editor), validada en el servidor. |
| Descargar el item en JSON que otra app pueda cargar | Download en el formato común v1.0 (favoritos, "lo que veo" y el mix del Modo Mood). |
| Subir un JSON y cargarlo en la base | `Favorites/Import`: valida contra el Anexo A, muestra vista previa y guarda. Cualquier usuario con sesión puede revisar un archivo; guardarlo requiere Admin o Editor. |
| Si no hay items guardados, mostrar items de las fuentes | El dashboard siempre muestra el contenido de las fuentes; los favoritos son una sección aparte. |
| Sección arriba para agregar fuentes (solo Admin) | Panel **"➕ Agregar fuente"** arriba del dashboard, visible solo para Admin. Se lee el feed antes de guardarlo en la tabla `Sources`. |
| 3. Página de configuración | **⚙ Configuración** (solo Admin), con dos pestañas: |
| 3.1 Asignar roles | Pestaña *Usuarios y roles* (`UsersController`). |
| 3.2 Guardar SECRETS | Pestaña *Secrets* (`SettingsController`): tabla `Settings`, valores cifrados con Data Protection y mostrados enmascarados (`••••1234`). La API los usa de inmediato. |
| Elemento sorpresa | **Modo Mood** (sección 5). |
| Tablas `Sources` y `SourceItems` | `Sources` con las columnas del enunciado (+ `Category` y `CreatedAt`). `SourceItems` lo cumple `Favorites`: guarda el item completo en JSON (`DataJson`), la fuente y la fecha, y además el usuario dueño, que el esquema base no tenía. El intercambio entre grupos va por el formato JSON v1.0, no por el nombre de las tablas. |
| Tabla `Secrets/Settings` ("to be defined") | `Settings (Id, Key, Value cifrado, Description, IsSecret, UpdatedAt, UpdatedBy)`. |

---

## 4.1 Roles, configuración y fuentes del Admin

| Rol | Qué puede hacer |
|---|---|
| Sin sesión | Ver la landing y el dashboard, descargar "lo que veo" y el mix |
| **Lector** (al registrarse) | Lo anterior + ver/descargar sus favoritos y revisar archivos JSON |
| **Editor** | Guardar y quitar favoritos, guardar el mix, importar JSON a la base |
| **Admin** | Todo lo anterior + Configuración (roles y secrets) + agregar/quitar fuentes |

- **Roles:** `PAW.Web/Infrastructure/AppRoles.cs` (roles y política) e `IdentitySeeder.cs` (crea roles y admin; pasa a Lector cualquier cuenta sin rol). Si el Admin cambia el rol de alguien, esa sesión se revalida en máximo 1 minuto.
- **Secrets:** `PAW.API/Infrastructure/DatabaseSettingsConfiguration.cs` agrega la tabla `Settings` como fuente de configuración, después de User Secrets. Un valor guardado en Configuración tiene prioridad; si se borra, se vuelve a usar el de User Secrets. Los conectores no cambiaron: siguen leyendo `ApiKeys:Giphy`. Solo se aceptan llaves bajo `ApiKeys:`, así la base nunca puede pisar la cadena de conexión ni la llave interna. Las llaves de cifrado quedan en `%LOCALAPPDATA%\ASP.NET\DataProtection-Keys` (fuera del repo); si se pierden, basta con volver a guardar el secret.
- **Fuentes del Admin:** `PAW.API/Sources/DynamicRssSource.cs` reutiliza el `RssNewsReader` de Keilyn sin modificarlo, solo con otra URL. `DynamicSourceRegistry` las mantiene en memoria y `ContentService` las suma a las 12 fijas, así aparecen en el dashboard, el Modo Mood, los filtros y los favoritos. Aceptan RSS 2.0 (`<item>`).
- **Tablas nuevas sin migración nueva:** `Sources` y `Settings` se crean con SQL idempotente en `DashboardDatabaseInitializer` y están marcadas con `ExcludeFromMigrations()`. La migración `InicialDashboard` que ya tiene cada integrante sigue sirviendo igual.

---

## 5. Modo Mood (elemento sorpresa)

El usuario elige cómo se siente (😄 Feliz, 😮‍💨 Estresado, 🥱 Aburrido, 🤔 Curioso, 💪 Motivado, 🥹 Nostálgico, 🌿 Tranquilo o 😴 Cansado):

1. Cada mood es un **perfil de búsqueda** (`MoodCatalog`). La misma API se consulta con términos distintos según el ánimo. Por ejemplo, "Estresado" pide olas en Pixabay, lofi en iTunes, `r/aww` en memes paisajes en el museo y la Tierra vista desde el espacio en la NASA.
2. La API consulta las 12 fuentes **en paralelo**, toma **un item al azar** de cada una y mezcla el orden. Cada "🎲 Otro mix" sale distinto.
3. El mix se puede **guardar completo en favoritos** (queda etiquetado con el mood y luego se filtra por mood) o **descargar como JSON v1.0**, listo para compartir con otro grupo.
4. Detalle visual: el color del navbar cambia según el mood y aparece una lluvia de emojis. Se desactiva si el sistema pide menos movimiento.

Si una API falla o no tiene resultados para el término del mood, se usa su contenido por defecto o se omite, y el mix sale igual con las demás.

---

## 6. Decisiones de diseño (para la defensa)

- **El navegador nunca llama a las APIs externas.** Pasa por Web → API. Así las API keys se quedan en el servidor y nunca terminan en un archivo exportado. Además la API cachea las respuestas 10 minutos, lo que cuida los límites (GIPHY beta: 100 consultas por hora) y acelera la demo.
- **Carga progresiva:** el dashboard pide las 12 fuentes en paralelo con `fetch`. Si una API está lenta o caída, solo ese contenedor muestra el error con un botón "Reintentar", y las otras cargan normal.
- **Validación propia en vez de una librería de JSON Schema:** `DashboardExportValidator` revisa el JSON crudo con las mismas reglas del Anexo A, sin paquetes extra. Valida el texto y no el objeto deserializado porque al deserializar se pierden errores clave, como `data` en forma de string o fechas sin `Z`. Las 21 pruebas lo cubren, incluido el ejemplo completo del documento.
- **Fechas siempre ISO UTC con Z:** al `JsonOptions` del Anexo B se le agregó `UtcDateTimeConverter`, porque SQL Server devuelve las fechas con `DateTimeKind.Unspecified` y sin el converter saldrían sin `Z`, lo que rompe la regla 2. Es el único cambio a las clases acordadas y no altera el formato.
- **Regla 5 (sin duplicados) en dos niveles:** en el código (upsert por fuente + item) y en la base (índice único `UX_Favorites_User_Source_Item`).
- **Base separada `PawDashboardDB`:** ProductDB (Tarea #2) ya tiene tablas `AspNet*` de otro esquema (EF6). Mezclarlas con Identity de .NET 8 hubiera roto las dos.
- **Identity en el Web y datos en la API, protegidos con llave interna:** el Web autentica (cookie) y le pasa el `userId` a la API en la ruta. Los endpoints `/api/favorites/*` exigen el header `X-Api-Key` (`InternalApiKeyMiddleware`, comparación en tiempo constante, falla cerrado si no hay llave configurada), así que solo el Web puede leer o cambiar datos de usuarios. El contenido público (`/api/content`, `/api/mood`, `/api/sources`) queda abierto para probarlo en Swagger. En producción esto se reemplazaría por JWT.
- **`RestProvider` con `IHttpClientFactory`:** la versión de la base creaba un `HttpClient` nuevo por llamada, lo que puede agotar los sockets. Ahora usa un cliente con nombre registrado con `AddRestProvider(...)`, sin cambiar la interfaz `IRestProvider` (ProductService sigue igual). Ahí mismo se configuran el header de la llave y el timeout.
- **Intercambio a prueba de archivos de otros grupos** (probado con un archivo con BOM, comentarios, comas finales, campos extra, fecha con 12 decimales, ids que solo difieren en mayúsculas y un id de 300 caracteres):
  - Se lee con tolerancia (BOM, comentarios y comas finales no son errores) y se escribe siempre estricto. Web y API usan exactamente las mismas reglas.
  - Fechas con más de 7 decimales (el schema lo permite) se leen bien.
  - Títulos, URLs y nombres van en `nvarchar(max)`: nunca falla por largo. Solo los ids tienen límite (fuente 100, item 250) porque forman el índice único; un item que lo pase se **omite con aviso** y el resto del archivo entra.
  - `SourceId` e `ItemId` usan collation binaria: "ABC" y "abc" son ids distintos, igual que en JSON.
  - La vista previa del import queda en memoria del servidor 20 minutos y el botón "Guardar" solo manda un token, así no se reenvían varios MB en un campo oculto.
- **Seguridad con archivos de otros grupos:** el contenido importado no es confiable. Solo se aceptan URLs `http(s)` (se bloquea `javascript:`), en JavaScript todo se pinta con `textContent` (nunca `innerHTML` con datos), todos los POST llevan antiforgery y el upload tiene un límite de 5 MB.
- **Caché por fuente:** 10 minutos por defecto; Pixabay usa 24 horas porque sus términos lo exigen.
- **Decisiones de mapeo:** en videos y audio, `url` es el archivo reproducible (.mp4 o .m4a), así otro grupo lo puede reproducir sin conocer la API; la página original queda en `data`. Las APIs que no traen fecha (memes, Pixabay, arte, chistes) usan la fecha de consulta. En los libros se usa el 1 de enero del año de publicación. A `data` se le quitan los campos de analítica de GIPHY y `_highlightResult` de Hacker News porque solo agregan peso.

---

## 7. Temas del curso que se aplican

| Tema (temario SC-701) | Dónde |
|---|---|
| Model Binding, validaciones y validación personalizada | `RegisterViewModel` + `[NotCommonPassword]`; `FavoriteFilter` con `[FromQuery]` / `[AsParameters]` |
| Vistas: layout, parciales, ViewData, foreach/switch | `_Layout`, `_LoginPartial`, `_MediaCard` (switch por mediaType) |
| HTTP: GET/POST, status, headers | ProblemDetails 400/404/502/503, header `X-Failed-Sources` |
| EF Core: DbContext, DbSet, migraciones, CRUD, Fluent API, relación de tablas | `DashboardDbContext` (Favorites 1:N AspNetUsers), `FavoriteRepository` |
| Procedimientos almacenados | `dbo.sp_GetFavoriteStats` (estadísticas en la página de favoritos) |
| Controladores asíncronos y minimal API | Todos los controladores son `async`; `/api/sources`, `/api/moods`, `/api/format`, `/api/health` y el CSV son minimal API |
| Generación de archivos (CSV) | `/api/favorites/{userId}/export.csv` (UTF-8 con BOM para Excel) |
| Inyección de dependencias: Transient, Scoped y Singleton | Conectores y `ContentService` como Singleton; DbContext, repositorio y servicios como Scoped |
| Excepciones personalizadas | `ContentSourceException`, `ExchangeValidationException`, `RestProviderException` + `ApiExceptionHandler` |
| Middleware propio | `InternalApiKeyMiddleware` (protege `/api/favorites/*`) |
| JsonResult / IActionResult / redirecciones | `DashboardController.Source` y `Mood` devuelven `JsonResult`; `File()`, `LocalRedirect` |
| Configuración con JSON e IConfiguration | `appsettings.json` (`Api`, `ConnectionStrings`, `ApiKeys`) + User Secrets |
| Métodos de testeo | Proyecto `PAW.Tests` (xUnit): 30 pruebas, incluidas las de los lectores RSS y Open-Meteo con un `IRestProvider` falso |
| Vistas de lista (buscar y ordenar) | Favoritos: búsqueda, 6 filtros y 6 órdenes en SQL |

---

## 8. Endpoints de PAW.API

| Método | Ruta | Qué hace |
|---|---|---|
| GET | `/api/sources` | Las 12 fuentes y si tienen key configurada |
| GET | `/api/content?q=&limit=` | Todas las fuentes en un archivo v1.0 |
| GET | `/api/content/{sourceId}?q=&limit=` | Una fuente en un archivo v1.0 |
| GET | `/api/moods` · `/api/mood/{moodId}` | Moods y mix sorpresa |
| GET | `/api/favorites/{userId}?q=&category=&mediaType=&sourceId=&mood=&from=&to=&sort=` | Buscar favoritos. **Todos los `/api/favorites/*` requieren el header `X-Api-Key`.** |
| POST / DELETE | `/api/favorites/{userId}` · `/api/favorites/{userId}/{id}` | Guardar o quitar un favorito |
| GET | `/api/favorites/{userId}/export` · `/export.csv` | Download JSON v1.0 o CSV |
| POST | `/api/favorites/{userId}/import` | Upload de un archivo v1.0 (valida, reemplaza duplicados e ignora campos desconocidos) |
| GET | `/api/favorites/{userId}/stats` | Estadísticas (procedimiento almacenado) |
| GET | `/api/format` · `/api/health` | Valores permitidos del formato y estado de la API |
| GET | `/Source` · `/Source/{id}` | Lectores de Keilyn: lista y una fuente en formato v1.0 |
| GET / POST | `/api/admin/sources` | Fuentes RSS del Admin (tabla `Sources`). El POST lee el feed antes de guardarlo. **Requiere `X-Api-Key`.** |
| DELETE | `/api/admin/sources/{id}` | Quitar una fuente del Admin |
| GET | `/api/admin/settings` | Secrets enmascarados y su origen (base, User Secrets o sin configurar) |
| PUT / DELETE | `/api/admin/settings/{name}` | Guardar (cifrado) o borrar `ApiKeys:{name}` |

---

## 9. Guion sugerido para la demo (5 minutos)

0. Abrir `https://localhost:7076`: **landing page**. Crear una cuenta nueva y mostrar que es **Lector** (al darle ♡ dice "solo lectura"). Entrar como `admin@mediahub.local`, ir a **⚙ Configuración → Usuarios y roles** y darle Editor. Mostrar la pestaña **Secrets** (valores enmascarados). En el dashboard, abrir **➕ Agregar fuente** y agregar un feed RSS: aparece como una fuente más.

1. Abrir el dashboard: las 12 APIs cargan en paralelo. Reproducir un video de Pixabay y una canción de iTunes.
3. Con la cuenta que ya es **Editor** (o con el admin), guardar 3 o 4 favoritos con el ♡ y abrir **Favoritos**: se ven las estadísticas del procedimiento almacenado y los filtros en SQL.
3. Crear una cuenta, guardar 3 o 4 favoritos con el ♡ y abrir **Favoritos**: se ven las estadísticas del procedimiento almacenado y los filtros en SQL.
4. **Modo Mood:** elegir "Estresado", pedir "Otro mix", luego "Guardar mix" y "Descargar mix".
5. Descargar los favoritos en JSON, abrir el archivo y mostrar `version`, `sources`, `items` y `data` como objeto.
6. **Importar** un archivo de otro grupo o `docs/ejemplos/ejemplo-valido.json` (el ejemplo del documento): vista previa y guardado. Después importar `docs/ejemplos/ejemplo-con-errores.json` para mostrar los mensajes de validación (fecha sin Z, `"mediaType": "Imagen"`, `data` como string, id con mayúsculas, item sin título).
7. Mostrar Swagger y un conector para explicar el patrón Strategy.
