# Actualización a .NET 9 y preparación para Railway Plan

## Overview

**Target**: Preparar `bot_net.csproj` para .NET 9 y desplegar la aplicación ASP.NET Core en Railway usando PostgreSQL.
**Scope**: Un proyecto ASP.NET Core SDK-style, con cambios coordinados en paquetes NuGet, configuración de Entity Framework Core, entrada de la aplicación y Dockerfile.

## Tasks

### 01-railway-net9-postgresql: Actualizar framework, dependencias, PostgreSQL y contenedor

Actualizar el proyecto único desde `net10.0` a `net9.0`, alineando las referencias de Microsoft Entity Framework Core y ASP.NET Core que estén fijadas explícitamente a la familia 10.0 con versiones 9.0.x compatibles. Sustituir el proveedor SQL Server por Npgsql Entity Framework Core 9.0.x sin modificar dependencias no relacionadas salvo que la restauración o compilación demuestre que son necesarias.

Adaptar `Program.cs` para registrar el contexto con `UseNpgsql` y `DefaultConnection`, aceptar tanto una cadena Npgsql estándar como una URL `postgresql://` de Railway, y activar `Npgsql.EnableLegacyTimestampBehavior` al inicio. Actualizar el `Dockerfile` para usar las imágenes SDK/runtime 9.0, escuchar en `8080` y establecer `ASPNETCORE_URLS` para Railway. Investigar primero las implementaciones actuales del contexto, la configuración y los scripts de migración para conservar su comportamiento.

**Done when**: El proyecto restaura y compila con `net9.0` sin errores ni advertencias; no queda una referencia a `Microsoft.EntityFrameworkCore.SqlServer`; existe una referencia Npgsql.EntityFrameworkCore.PostgreSQL 9.0.x; `Program.cs` usa `DefaultConnection`, normaliza de forma segura una URL PostgreSQL de Railway y configura el comportamiento de timestamps; y el Dockerfile usa exactamente SDK/ASP.NET 9.0, expone 8080 y define `ASPNETCORE_URLS=http://+:8080`.
