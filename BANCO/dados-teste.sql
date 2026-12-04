USE [EnsalamentoDB];
GO

-- Dados ficticios para demonstracao. O script pode ser executado novamente.
-- Ele nao apaga nem altera os registros existentes.
-- Para atualizar dados ja inseridos pela versao anterior, execute renomear-dados-teste.sql.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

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
DECLARE @Turno NVARCHAR(40) = N'Manha';

IF NOT EXISTS (SELECT 1 FROM dbo.Cursos WHERE Id = @CursoId)
    INSERT INTO dbo.Cursos (Id, Nome, TipoOferta)
    VALUES (@CursoId, N'Curso Tecnico de Automacao - Demonstracao', N'Tecnico');

IF NOT EXISTS (SELECT 1 FROM dbo.Ucs WHERE Id = @UcId)
    INSERT INTO dbo.Ucs (Id, CursoId, Nome, CargaHoraria, TipoAmbienteRequerido)
    VALUES (@UcId, @CursoId, N'Programacao de CLP - Demonstracao', 8, N'Laboratorio');

IF NOT EXISTS (SELECT 1 FROM dbo.Turmas WHERE Id = @Turma1Id)
    INSERT INTO dbo.Turmas (Id, CursoId, Codigo, Turno, QtdAlunos, Inicio, Fim)
    VALUES (@Turma1Id, @CursoId, N'DEMO-AUT-20261203-001', @Turno, 24, '2026-12-03', '2026-12-11');

IF NOT EXISTS (SELECT 1 FROM dbo.Turmas WHERE Id = @Turma2Id)
    INSERT INTO dbo.Turmas (Id, CursoId, Codigo, Turno, QtdAlunos, Inicio, Fim)
    VALUES (@Turma2Id, @CursoId, N'DEMO-AUT-20261203-002', @Turno, 22, '2026-12-03', '2026-12-11');

IF NOT EXISTS (SELECT 1 FROM dbo.Docentes WHERE Id = @Docente1Id)
    INSERT INTO dbo.Docentes (Id, Nome, CargaMaximaSemanal)
    VALUES (@Docente1Id, N'Ana Instrutora - Demonstracao', 12);

IF NOT EXISTS (SELECT 1 FROM dbo.Docentes WHERE Id = @Docente2Id)
    INSERT INTO dbo.Docentes (Id, Nome, CargaMaximaSemanal)
    VALUES (@Docente2Id, N'Bruno Instrutor - Demonstracao', 12);

IF NOT EXISTS (SELECT 1 FROM dbo.Habilitacoes WHERE DocenteId = @Docente1Id AND UcId = @UcId)
    INSERT INTO dbo.Habilitacoes (DocenteId, UcId) VALUES (@Docente1Id, @UcId);

IF NOT EXISTS (SELECT 1 FROM dbo.Habilitacoes WHERE DocenteId = @Docente2Id AND UcId = @UcId)
    INSERT INTO dbo.Habilitacoes (DocenteId, UcId) VALUES (@Docente2Id, @UcId);

IF NOT EXISTS (SELECT 1 FROM dbo.Ambientes WHERE Id = @Ambiente1Id)
    INSERT INTO dbo.Ambientes (Id, Nome, Tipo, Capacidade)
    VALUES (@Ambiente1Id, N'Laboratorio de Automacao A - Demonstracao', N'Laboratorio', 30);

IF NOT EXISTS (SELECT 1 FROM dbo.Ambientes WHERE Id = @Ambiente2Id)
    INSERT INTO dbo.Ambientes (Id, Nome, Tipo, Capacidade)
    VALUES (@Ambiente2Id, N'Laboratorio de Automacao B - Demonstracao', N'Laboratorio', 30);

IF NOT EXISTS (SELECT 1 FROM dbo.Ambientes WHERE Id = @Ambiente3Id)
    INSERT INTO dbo.Ambientes (Id, Nome, Tipo, Capacidade)
    VALUES (@Ambiente3Id, N'Laboratorio sem bancada - Demonstracao', N'Laboratorio', 30);

IF NOT EXISTS (SELECT 1 FROM dbo.Equipamentos WHERE Id = @EquipamentoId)
    INSERT INTO dbo.Equipamentos (Id, Nome)
    VALUES (@EquipamentoId, N'Bancada de CLP - Demonstracao');

IF NOT EXISTS (
    SELECT 1 FROM dbo.AmbienteEquipamentos
    WHERE AmbienteId = @Ambiente1Id AND EquipamentoId = @EquipamentoId
)
    INSERT INTO dbo.AmbienteEquipamentos (AmbienteId, EquipamentoId)
    VALUES (@Ambiente1Id, @EquipamentoId);

IF NOT EXISTS (
    SELECT 1 FROM dbo.AmbienteEquipamentos
    WHERE AmbienteId = @Ambiente2Id AND EquipamentoId = @EquipamentoId
)
    INSERT INTO dbo.AmbienteEquipamentos (AmbienteId, EquipamentoId)
    VALUES (@Ambiente2Id, @EquipamentoId);

IF NOT EXISTS (
    SELECT 1 FROM dbo.UcEquipamentos
    WHERE UcId = @UcId AND EquipamentoId = @EquipamentoId
)
    INSERT INTO dbo.UcEquipamentos (UcId, EquipamentoId)
    VALUES (@UcId, @EquipamentoId);

DECLARE @Slots TABLE (
    Slot INT NOT NULL PRIMARY KEY,
    Inicio TIME NOT NULL,
    Fim TIME NOT NULL
);

INSERT INTO @Slots (Slot, Inicio, Fim)
VALUES (0, '08:00', '09:00'), (1, '09:00', '10:00'), (2, '10:00', '11:00');

INSERT INTO dbo.HorariosSlots (Turno, Slot, Inicio, Fim)
SELECT @Turno, s.Slot, s.Inicio, s.Fim
FROM @Slots AS s
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.HorariosSlots AS existing
    WHERE existing.Turno = @Turno AND existing.Slot = s.Slot
);

DECLARE @OutrosTurnos TABLE (
    Turno NVARCHAR(40) NOT NULL,
    Slot INT NOT NULL,
    Inicio TIME NOT NULL,
    Fim TIME NOT NULL,
    PRIMARY KEY (Turno, Slot)
);

INSERT INTO @OutrosTurnos (Turno, Slot, Inicio, Fim)
VALUES
    (N'Tarde', 0, '13:00', '14:00'),
    (N'Tarde', 1, '14:00', '15:00'),
    (N'Tarde', 2, '15:00', '16:00'),
    (N'Tarde', 3, '16:00', '17:00'),
    (N'Noite', 0, '18:00', '19:00'),
    (N'Noite', 1, '19:00', '20:00'),
    (N'Noite', 2, '20:00', '21:00'),
    (N'Noite', 3, '21:00', '22:00');

INSERT INTO dbo.HorariosSlots (Turno, Slot, Inicio, Fim)
SELECT slots.Turno, slots.Slot, slots.Inicio, slots.Fim
FROM @OutrosTurnos AS slots
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.HorariosSlots AS existing
    WHERE existing.Turno = slots.Turno
      AND existing.Slot = slots.Slot
);

DECLARE @Dias TABLE (
    DiaSemana NVARCHAR(40) NOT NULL PRIMARY KEY
);

INSERT INTO @Dias (DiaSemana)
VALUES (N'Segunda'), (N'Terca'), (N'Quarta'), (N'Quinta'), (N'Sexta');

DECLARE @TurnosDisponiveis TABLE (
    Turno NVARCHAR(40) NOT NULL PRIMARY KEY
);

INSERT INTO @TurnosDisponiveis (Turno)
VALUES (@Turno), (N'Tarde'), (N'Noite');

DECLARE @Disponibilidades TABLE (
    Id UNIQUEIDENTIFIER NOT NULL,
    DocenteId UNIQUEIDENTIFIER NOT NULL,
    DiaSemana NVARCHAR(40) NOT NULL,
    Turno NVARCHAR(40) NOT NULL
);

INSERT INTO @Disponibilidades (Id, DocenteId, DiaSemana, Turno)
SELECT NEWID(), docente.Id, dia.DiaSemana, turno.Turno
FROM (VALUES (@Docente1Id), (@Docente2Id)) AS docente(Id)
CROSS JOIN @Dias AS dia
CROSS JOIN @TurnosDisponiveis AS turno;

INSERT INTO dbo.Disponibilidades (Id, DocenteId, DiaSemana, Turno)
SELECT d.Id, d.DocenteId, d.DiaSemana, d.Turno
FROM @Disponibilidades AS d
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.Disponibilidades AS existing
    WHERE existing.DocenteId = d.DocenteId
      AND existing.DiaSemana = d.DiaSemana
      AND existing.Turno = d.Turno
);

DECLARE @BloqueioId UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000030';

IF NOT EXISTS (SELECT 1 FROM dbo.Bloqueios WHERE Id = @BloqueioId)
    INSERT INTO dbo.Bloqueios (Id, AmbienteId, Inicio, Fim, Motivo)
    VALUES (
        @BloqueioId,
        @Ambiente1Id,
        '2026-12-03T08:00:00',
        '2026-12-03T09:00:00',
        N'Manutencao do laboratorio - demonstracao'
    );

DECLARE @AlocacaoId UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000031';

IF NOT EXISTS (SELECT 1 FROM dbo.Alocacoes WHERE Id = @AlocacaoId)
    INSERT INTO dbo.Alocacoes (
        Id, TurmaId, UcId, DocenteId, AmbienteId, DiaSemana, Slot, Turno, DataAula
    )
    VALUES (
        @AlocacaoId,
        @Turma1Id,
        @UcId,
        @Docente1Id,
        @Ambiente2Id,
        N'Quinta',
        1,
        @Turno,
        '2026-12-03'
    );

DECLARE @AvisoId UNIQUEIDENTIFIER = 'A0000000-0000-0000-0000-000000000032';

IF NOT EXISTS (SELECT 1 FROM dbo.Avisos WHERE Id = @AvisoId)
    INSERT INTO dbo.Avisos (Id, AlocacaoId, Tipo, Mensagem, CriadoEm)
    VALUES (
        @AvisoId,
        @AlocacaoId,
        N'Informacao',
        N'Aviso ficticio para validar o mural.',
        SYSUTCDATETIME()
    );

COMMIT TRANSACTION;
GO

SELECT
    t.Codigo AS Turma,
    t.Turno,
    uc.Nome AS UnidadeCurricular,
    uc.CargaHoraria,
    t.Inicio,
    t.Fim,
    a.DataAula AS AulaDeExemplo,
    hs.Inicio AS HorarioInicio,
    hs.Fim AS HorarioFim,
    amb.Nome AS Ambiente
FROM dbo.Turmas AS t
INNER JOIN dbo.Ucs AS uc ON uc.CursoId = t.CursoId
LEFT JOIN dbo.Alocacoes AS a ON a.TurmaId = t.Id AND a.UcId = uc.Id
LEFT JOIN dbo.HorariosSlots AS hs ON hs.Turno = a.Turno AND hs.Slot = a.Slot
LEFT JOIN dbo.Ambientes AS amb ON amb.Id = a.AmbienteId
WHERE t.Id IN (
    'A0000000-0000-0000-0000-000000000003',
    'A0000000-0000-0000-0000-000000000004'
)
ORDER BY t.Codigo, a.DataAula, a.Slot;
GO
