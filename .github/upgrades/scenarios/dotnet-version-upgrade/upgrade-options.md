# Opciones de actualización

## Estrategia
- **All-at-Once** (seleccionada): solución de un único proyecto SDK-style; se aplican conjuntamente el cambio de framework, la sustitución del proveedor de base de datos y la preparación del contenedor.

## Alcance adicional solicitado
- Cambiar Entity Framework Core y paquetes ASP.NET relacionados a versiones 9.0.x compatibles con `net9.0`.
- Sustituir `Microsoft.EntityFrameworkCore.SqlServer` por `Npgsql.EntityFrameworkCore.PostgreSQL` 9.0.x.
- Mantener compatibilidad con cadenas de conexión URL de Railway.
