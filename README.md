# bot_net

Portal de soporte para clientes de una cuenta de streaming. El cliente verifica su membresía con su número de celular y, si está vigente, consulta el último correo de servicio (código de verificación o enlace de acción) asociado a su correo electrónico.

## Stack

- ASP.NET Core MVC (.NET 9)
- Bootstrap 5 + jQuery (wwwroot)
- Google Sheets publicado como CSV (membresías)
- Gmail por IMAP con contraseña de aplicación (notificaciones)
- PostgreSQL / EF Core (registrado, todavía sin uso funcional)
- Docker + Railway

## Flujo

1. `GET /` muestra el formulario de celular.
2. `POST /Verificar` normaliza el número, lee el CSV de membresías y valida la fecha de corte.
3. Si la membresía está vigente, guarda en sesión el celular, el estado y (si existe) el correo registrado.
4. `GET /VerCodigo` muestra el formulario de correo.
5. `POST /Consultar` busca en Gmail el último mensaje dirigido a ese correo y muestra el resultado.
6. `POST /Salir` cierra la sesión.

## Estructura

```text
Controllers/HomeController.cs        Flujo de acceso, consulta y cierre de sesión
Services/GoogleSheetService.cs       Lectura y caché del CSV de membresías
Services/GmailService.cs             Búsqueda IMAP, extracción de código/enlace y sanitización
Services/FechaPeru.cs                Fechas del negocio en hora de Perú (UTC-5)
Filters/ClienteVerificadoAttribute.cs Filtro de sesión aplicado a VerCodigo y Consultar
Data/                                DbContext y entidad Cliente (sin uso funcional todavía)
Views/Home/                          Pantallas del flujo
wwwroot/                             Bootstrap, jQuery y estilos
```

## Ejecutar en local

Requisitos: .NET SDK 9 o superior.

```powershell
cd bot_net
$env:GMAIL_USER="cuenta@gmail.com"
$env:GMAIL_APP_PASSWORD="contraseña-de-aplicación"
$env:GoogleSheet__CsvUrl="https://docs.google.com/spreadsheets/d/.../export?format=csv"
$env:ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=BotNet;Username=postgres;Password=tu-contraseña"
dotnet run
```

La URL por defecto es `http://localhost:5082` (ver `Properties/launchSettings.json`).

### Variables de entorno

| Variable | Obligatoria | Descripción |
|---|---|---|
| `GMAIL_USER` | Sí | Cuenta de Gmail que recibe las notificaciones |
| `GMAIL_APP_PASSWORD` | Sí | Contraseña de aplicación de Google (no la contraseña normal) |
| `GoogleSheet__CsvUrl` | Sí | URL CSV publicada del Google Sheet |
| `ConnectionStrings__DefaultConnection` | No | Cadena PostgreSQL o URL `postgresql://` del proveedor |
| `PORT` | No | Puerto que asigna Render u otro proveedor; la app lo usa si existe |

## Formato del Google Sheet

La fila de encabezados debe contener, como mínimo:

| celular | CORTE |
|---|---|
| 987654321 | 2026-12-31 |

Opcionalmente puede incluir una columna `correo` (o `email`):

| celular | CORTE | correo |
|---|---|---|
| 987654321 | 2026-12-31 | cliente@ejemplo.com |

Si la columna `correo` existe y tiene un valor válido, el cliente **solo podrá consultar ese correo**. Si no existe, se mantiene el comportamiento anterior (cualquier correo) por compatibilidad.

## Seguridad aplicada

- Validación de celular y antiforgery en todos los POST.
- Sesión con cookie `HttpOnly`, `SameSite=Lax` y `Secure` cuando la petición es HTTPS.
- Límite de 15 solicitudes por minuto por IP en `Verificar` y `Consultar`.
- Búsqueda IMAP acotada a los últimos 30 días y a mensajes dirigidos al correo.
- HTML del correo sanitizado y mostrado en un `iframe` con `sandbox` y CSP interna; se eliminan scripts, formularios, estilos remotos, enlaces e imágenes externas.
- Cabeceras `X-Content-Type-Options`, `Referrer-Policy`, `X-Frame-Options` y `Permissions-Policy`.
- Secretos fuera del repositorio (`.gitignore` y `.dockerignore` excluyen `secrets/`).

## Estado y limitaciones

- La caché del CSV dura 2 minutos; un cambio en el Sheet puede tardar ese tiempo en reflejarse.
- La sesión se guarda en memoria: un reinicio del contenedor cierra las sesiones activas.
- PostgreSQL/EF Core está registrado pero no se usa para el flujo actual. Se puede eliminar o aprovechar para persistir clientes y auditoría.
- `Filters/ClienteVerificadoAttribute.cs` y las vistas `Alerta`/`AccesoDenegado` no están en uso.
- El proyecto no tiene pruebas automatizadas todavía.
- La URL CSV de `appsettings.json` está en el repositorio. Si el Sheet es público, cualquier persona con esa URL puede leer los datos: conviene hacerlo privado y entregar el CSV mediante la API de Google o un backend propio.

## Docker / Render

```powershell
docker build -t bot-net .
docker run --rm -p 8080:8080 `
  -e GMAIL_USER="..." `
  -e GMAIL_APP_PASSWORD="..." `
  -e GoogleSheet__CsvUrl="..." `
  bot-net
```

El contenedor escucha en `8080`. `render.yaml` usa `/health` como healthcheck.

### Desplegar en Render

El archivo `render.yaml` define un servicio Docker con el endpoint `/health`. Para desplegarlo:

1. Crea una base de datos PostgreSQL en Neon o utiliza una instancia PostgreSQL existente.
2. Copia la cadena de conexión PostgreSQL que te proporcione el proveedor.
3. En Render, selecciona **New > Blueprint** y conecta este repositorio.
4. Render detectará `render.yaml` y creará el servicio web.
5. Configura estas variables en el servicio, sin subirlas al repositorio:

   - `GMAIL_USER`
   - `GMAIL_APP_PASSWORD`
   - `GoogleSheet__CsvUrl`
   - `ConnectionStrings__DefaultConnection`

6. Confirma el despliegue y verifica `https://TU-DOMINIO.onrender.com/health`.

El servicio gratuito puede suspenderse cuando no recibe tráfico. La primera petición después de la suspensión puede tardar unos segundos. La sesión actual se guarda en memoria y se pierde cuando Render reinicia el contenedor.
