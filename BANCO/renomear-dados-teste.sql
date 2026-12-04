USE [EnsalamentoDB];
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @TurnoAntigo NVARCHAR(40) = N'TESTE-MANHA';
DECLARE @TurnoNovo NVARCHAR(40) = N'Manha';
DECLARE @CursoId UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000001';
DECLARE @UcId UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000002';
DECLARE @Turma1Id UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000003';
DECLARE @Turma2Id UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000004';
DECLARE @Docente1Id UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000005';
DECLARE @Docente2Id UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000006';
DECLARE @Ambiente1Id UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000007';
DECLARE @Ambiente2Id UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000008';
DECLARE @Ambiente3Id UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000009';
DECLARE @EquipamentoId UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000010';
DECLARE @BloqueioId UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000030';
DECLARE @AvisoId UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000032';

IF EXISTS (
    SELECT 1 FROM dbo.Turmas
    WHERE Turno = @TurnoAntigo AND Id NOT IN (@Turma1Id, @Turma2Id)
)
    THROW 51001, 'O turno antigo esta sendo usado por outras turmas. Nenhuma alteracao foi aplicada.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.Alocacoes
    WHERE Turno = @TurnoAntigo AND TurmaId NOT IN (@Turma1Id, @Turma2Id)
)
    THROW 51002, 'O turno antigo esta sendo usado por alocacoes fora dos dados de demonstracao.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.Disponibilidades
    WHERE Turno = @TurnoAntigo AND DocenteId NOT IN (@Docente1Id, @Docente2Id)
)
    THROW 51003, 'O turno antigo esta sendo usado por disponibilidades de outros docentes.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.HorariosSlots
    WHERE Turno = @TurnoAntigo AND Slot NOT IN (0, 1, 2)
)
    THROW 51004, 'O turno antigo possui slots adicionais. Revise-os antes de renomear.', 1;

IF EXISTS (
    SELECT required.Slot
    FROM (VALUES (0), (1), (2)) AS required(Slot)
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.HorariosSlots AS target
        WHERE target.Turno = @TurnoNovo AND target.Slot = required.Slot
    )
    AND NOT EXISTS (
        SELECT 1 FROM dbo.HorariosSlots AS source
        WHERE source.Turno = @TurnoAntigo AND source.Slot = required.Slot
    )
)
    THROW 51005, 'Nao foram encontrados todos os horarios necessarios para migrar os slots.', 1;

INSERT INTO dbo.HorariosSlots (Turno, Slot, Inicio, Fim)
SELECT @TurnoNovo, source.Slot, source.Inicio, source.Fim
FROM dbo.HorariosSlots AS source
WHERE source.Turno = @TurnoAntigo
  AND NOT EXISTS (
      SELECT 1 FROM dbo.HorariosSlots AS target
      WHERE target.Turno = @TurnoNovo AND target.Slot = source.Slot
  );

DELETE oldAvailability
FROM dbo.Disponibilidades AS oldAvailability
WHERE oldAvailability.Turno = @TurnoAntigo
  AND oldAvailability.DocenteId IN (@Docente1Id, @Docente2Id)
  AND EXISTS (
      SELECT 1
      FROM dbo.Disponibilidades AS newAvailability
      WHERE newAvailability.DocenteId = oldAvailability.DocenteId
        AND newAvailability.DiaSemana = oldAvailability.DiaSemana
        AND newAvailability.Turno = @TurnoNovo
  );

UPDATE dbo.Disponibilidades
SET Turno = @TurnoNovo
WHERE Turno = @TurnoAntigo
  AND DocenteId IN (@Docente1Id, @Docente2Id);

UPDATE dbo.Turmas
SET Turno = @TurnoNovo
WHERE Id IN (@Turma1Id, @Turma2Id);

UPDATE dbo.Alocacoes
SET Turno = @TurnoNovo
WHERE TurmaId IN (@Turma1Id, @Turma2Id)
  AND Turno = @TurnoAntigo;

UPDATE dbo.Cursos
SET Nome = N'Curso Tecnico de Automacao - Demonstracao'
WHERE Id = @CursoId;

UPDATE dbo.Ucs
SET Nome = N'Programacao de CLP - Demonstracao'
WHERE Id = @UcId;

UPDATE dbo.Turmas
SET Codigo = CASE Id
    WHEN @Turma1Id THEN N'DEMO-AUT-20261203-001'
    WHEN @Turma2Id THEN N'DEMO-AUT-20261203-002'
END
WHERE Id IN (@Turma1Id, @Turma2Id);

UPDATE dbo.Docentes
SET Nome = CASE Id
    WHEN @Docente1Id THEN N'Ana Instrutora - Demonstracao'
    WHEN @Docente2Id THEN N'Bruno Instrutor - Demonstracao'
END
WHERE Id IN (@Docente1Id, @Docente2Id);

UPDATE dbo.Ambientes
SET Nome = CASE Id
    WHEN @Ambiente1Id THEN N'Laboratorio de Automacao A - Demonstracao'
    WHEN @Ambiente2Id THEN N'Laboratorio de Automacao B - Demonstracao'
    WHEN @Ambiente3Id THEN N'Laboratorio sem bancada - Demonstracao'
END
WHERE Id IN (@Ambiente1Id, @Ambiente2Id, @Ambiente3Id);

UPDATE dbo.Equipamentos
SET Nome = N'Bancada de CLP - Demonstracao'
WHERE Id = @EquipamentoId;

UPDATE dbo.Bloqueios
SET Motivo = N'Manutencao do laboratorio - demonstracao'
WHERE Id = @BloqueioId;

UPDATE dbo.Avisos
SET Tipo = N'Informacao',
    Mensagem = N'Aviso ficticio para validar o mural.'
WHERE Id = @AvisoId;

DELETE FROM dbo.HorariosSlots
WHERE Turno = @TurnoAntigo;

COMMIT TRANSACTION;
GO
