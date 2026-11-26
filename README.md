## Uso de IA
- Herramientas: Codex y ChatGPT; Docker Desktop ejecutó SQL Server 2022 localmente y DBeaver permitió administrar la BD y ejecutar scripts.
- Instrucción útil 1: avanzar por etapas, leyendo los requisitos y revisando los archivos antes de cambiarlos.
- Instrucción útil 2: validar trabajadores y duplicados en modo de solo lectura antes de habilitar la importación.
- Contratiempo SQL: DBeaver no procesó `GO` como esperaba; ejecuté los lotes por separado y comprobé el procedimiento.
- Contratiempo de conexión: Codex no tenía acceso a la variable de mi terminal, así que no podía comprobar la conexión real desde su proceso.
- Decisión: creé un `appsettings.json` local para no volver a ingresar la cadena completa en cada comando; pedí a Codex que lo leyera.
- Comprobé manualmente la base, el procedimiento, la importación y que una validación posterior detectara las marcaciones como duplicadas.
- Verificación automatizada: compilación correcta y 29 pruebas xUnit aprobadas.
- Tiempo invertido: aproximadamente 4 horas, incluyendo familiarizarme con este flujo de trabajo.

## Registro de uso de IA

La conversación de trabajo está disponible en [Conversacion_ChatGPT.pdf](./Conversacion_ChatGPT.pdf).
