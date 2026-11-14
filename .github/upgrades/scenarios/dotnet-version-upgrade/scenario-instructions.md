# Actualización a .NET 9 y preparación para Railway

## Preferences
- **Flow Mode**: Automatic
- **Target Framework**: net9.0
- **Deployment target**: Railway con PostgreSQL
- **Database provider**: Npgsql.EntityFrameworkCore.PostgreSQL 9.0.x
- **Container port**: 8080

## Source Control
- **Source Branch**: main
- **Working Branch**: upgrade-dotnet-9
- **Pending Changes**: None
- **Commit Strategy**: After Each Task
- **Branch Sync**: Auto (Merge)

## Strategy
**Selected**: All-at-Once
**Rationale**: La evaluación detectó una única aplicación ASP.NET Core SDK-style sin incidencias de compatibilidad; el cambio solicitado de proveedor de base de datos y la configuración de Railway se validarán en el mismo ciclo.

### Execution Constraints
- Aplicar el cambio de framework, paquetes, proveedor PostgreSQL, configuración de conexión y Docker como una unidad coherente.
- Restaurar paquetes antes de compilar y resolver cualquier error NU/MS/CS resultante.
- Validar que la cadena `postgresql://` se normaliza correctamente sin almacenar secretos en el repositorio.
- Verificar compilación sin errores ni advertencias y revisar el diff final antes de completar.

## Preferences
- **Commit Strategy**: Single Commit at End

## Key Decisions Log
- La estrategia All-at-Once cambia la estrategia de commit a un único commit final para mantener la preparación de despliegue atómica.

## Key Decisions Log
- Se mantiene el alcance solicitado: .NET 10 → .NET 9, SQL Server → PostgreSQL y Docker preparado para Railway.
- Se prioriza la compatibilidad con el formato de URL de conexión de Railway y la configuración Razor/ASP.NET existente.
