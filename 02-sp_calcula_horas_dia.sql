-- Prueba técnica Genera · Kit 02: procedimiento a revisar
-- Contrato de salida (NO cambiar nombres ni tipos de columna):
--   TrabajadorId INT · Rut · Nombre · Turno · Entrada DATETIME2 · Salida DATETIME2
--   HorasTrabajadas DECIMAL(5,2) (0.00 si falta entrada o salida) · AtrasoMin INT (0 si no hay atraso) · Estado ('Completo' | 'Sin salida' | 'Ausente')
-- Debe listar a TODOS los trabajadores activos de la empresa que tengan turno asignado ese día, incluidos los ausentes.
-- Prueba: EXEC dbo.sp_calcula_horas_dia @EmpresaId = 1, @Fecha = '2026-09-15';

IF OBJECT_ID('dbo.sp_calcula_horas_dia','P') IS NOT NULL DROP PROCEDURE dbo.sp_calcula_horas_dia;
GO
CREATE PROCEDURE dbo.sp_calcula_horas_dia
    @EmpresaId INT,
    @Fecha     DATE
AS
BEGIN
    SET NOCOUNT ON;

    -- Se usan límites DATETIME2 para mantener los predicados sargables sobre FechaHora.
    DECLARE @InicioDia DATETIME2(0) = CAST(@Fecha AS DATETIME2(0));
    DECLARE @FinDia    DATETIME2(0) = DATEADD(DAY, 1, @InicioDia);

    SELECT
        t.TrabajadorId,
        t.Rut,
        t.Nombre,
        tu.Nombre AS Turno,
        entrada.Entrada,
        salida.Salida,
        CASE
            WHEN entrada.Entrada IS NULL OR salida.Salida IS NULL
                THEN CAST(0.00 AS DECIMAL(5,2))
            ELSE CAST(DATEDIFF(MINUTE, entrada.Entrada, salida.Salida) / 60.0 AS DECIMAL(5,2))
        END AS HorasTrabajadas,
        CASE
            WHEN entrada.Entrada IS NULL THEN CAST(0 AS INT)
            WHEN CAST(entrada.Entrada AS TIME) > tu.HoraEntrada
                THEN DATEDIFF(MINUTE, tu.HoraEntrada, CAST(entrada.Entrada AS TIME))
            ELSE CAST(0 AS INT)
        END AS AtrasoMin,
        CASE
            WHEN entrada.Entrada IS NULL THEN 'Ausente'
            WHEN salida.Salida IS NULL THEN 'Sin salida'
            ELSE 'Completo'
        END AS Estado
    FROM dbo.Trabajador t
    INNER JOIN dbo.TrabajadorTurno tt ON tt.TrabajadorId = t.TrabajadorId AND tt.Fecha = @Fecha
    INNER JOIN dbo.Turno tu           ON tu.TurnoId = tt.TurnoId
    -- El LEFT JOIN filtrado por fecha eliminaba ausentes; OUTER APPLY conserva la fila base.
    OUTER APPLY
    (
        -- Supuesto documentado: se conserva la primera entrada del día asignado.
        SELECT MIN(m.FechaHora) AS Entrada
        FROM dbo.Marcacion m
        WHERE m.TrabajadorId = t.TrabajadorId
          AND m.Tipo = 'E'
          AND m.FechaHora >= @InicioDia
          AND m.FechaHora < @FinDia
    ) entrada
    OUTER APPLY
    (
        -- En turnos nocturnos la salida se busca al día siguiente; exigir que sea posterior
        -- a la entrada evita reutilizar la salida del turno nocturno anterior.
        SELECT MAX(m.FechaHora) AS Salida
        FROM dbo.Marcacion m
        WHERE m.TrabajadorId = t.TrabajadorId
          AND m.Tipo = 'S'
          AND entrada.Entrada IS NOT NULL
          AND m.FechaHora > entrada.Entrada
          AND m.FechaHora >= CASE WHEN tu.CruzaMedianoche = 1 THEN @FinDia ELSE @InicioDia END
          AND m.FechaHora < DATEADD(DAY, CASE WHEN tu.CruzaMedianoche = 1 THEN 2 ELSE 1 END, @InicioDia)
    ) salida
    WHERE t.EmpresaId = @EmpresaId
      AND t.Activo = 1
    ORDER BY t.Nombre;
END
GO

-- Índice recomendado: permite buscar por trabajador y rango de FechaHora sin convertir la columna.
CREATE INDEX IX_Marcacion_TrabajadorId_FechaHora
    ON dbo.Marcacion (TrabajadorId, FechaHora)
    INCLUDE (Tipo);
