# 01-railway-net9-postgresql: Actualizar framework, dependencias, PostgreSQL y contenedor

Actualizar el proyecto único desde `net10.0` a `net9.0`, alineando las referencias de Microsoft Entity Framework Core y ASP.NET Core que estén fijadas explícitamente a la familia 10.0 con versiones 9.0.x compatibles. Sustituir el proveedor SQL Server por Npgsql Entity Framework Core 9.0.x sin modificar dependencias no relacionadas salvo que la restauración o compilación demuestre que son necesarias.

Adaptar `Program.cs` para registrar el contexto con `UseNpgsql` y `DefaultConnection`, aceptar tanto una cadena Npgsql estándar como una URL `postgresql://` de Railway, y activar `Npgsql.EnableLegacyTimestampBehavior` al inicio. Actualizar el `Dockerfile` para usar las imágenes SDK/runtime 9.0, escuchar en `8080` y establecer `ASPNETCORE_URLS` para Railway. Investigar primero las implementaciones actuales del contexto, la configuración y los scripts de migración para conservar su comportamiento.

**Done when**: El proyecto restaura y compila con `net9.0` sin errores ni advertencias; no queda una referencia a `Microsoft.EntityFrameworkCore.SqlServer`; existe una referencia Npgsql.EntityFrameworkCore.PostgreSQL 9.0.x; `Program.cs` usa `DefaultConnection`, normaliza de forma segura una URL PostgreSQL de Railway y configura el comportamiento de timestamps; y el Dockerfile usa exactamente SDK/ASP.NET 9.0, expone 8080 y define `ASPNETCORE_URLS=http://+:8080`.

## Research Findings

- **Proyecto afectado**: `bot_net.csproj`, único proyecto de la solución; ya es SDK-style y actualmente apunta a `net10.0`.
- **Paquetes declarados**: `AngleSharp` 1.10.1, `Google.Apis.Auth.AspNetCore3` 1.70.0, `Google.Apis.Gmail.v1` 1.72.0.3966 y `Microsoft.EntityFrameworkCore.SqlServer` 10.0.0. No se detectó CPM ni archivos `Directory.Packages.props`; las versiones están en el `.csproj`.
- **Proveedor actual**: `Program.cs:16-17` registra `ApplicationDbContext` mediante `UseSqlServer` y usa una propiedad inexistente/no recomendada (`builder.ConnectionStrings.DefaultConnection`) en lugar de `GetConnectionString`.
- **Modelo de datos**: `Data/ApplicationDbContext.cs` es EF Core y configura `Cliente.FechaVencimiento` como `date`; no se detectaron inicializadores ni migraciones en la búsqueda inicial.
- **Configuración**: `appsettings.json:8-10` contiene una cadena LocalDB de SQL Server. La aplicación debe tomar `ConnectionStrings:DefaultConnection` desde configuración/variables de entorno de Railway; se evitará hardcodear credenciales.
- **Contenedor**: `Dockerfile` ya usa SDK/runtime 9.0, expone 8080 y define `ASPNETCORE_URLS=http://+:8080`; se verificará y conservará exactamente ese contrato.
- **Assessment**: 1 proyecto, 36 paquetes transitivos/directos identificados, 0 incidencias de compatibilidad reportadas por el análisis; el cambio de proveedor solicitado no fue cubierto por el assessment automático y requiere validación mediante restore/build.
- **Stubs**: no se encontraron marcadores `// STUB:` en archivos C#.
