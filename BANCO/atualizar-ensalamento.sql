USE EnsalamentoDB;
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH(N'dbo.Alocacoes', N'Turno') IS NULL
    ALTER TABLE dbo.Alocacoes ADD Turno NVARCHAR(40) NULL;
GO

UPDATE a
SET Turno = t.Turno
FROM dbo.Alocacoes AS a
INNER JOIN dbo.Turmas AS t ON t.Id = a.TurmaId
WHERE a.Turno IS NULL;

IF EXISTS (SELECT 1 FROM dbo.Alocacoes WHERE Turno IS NULL)
    THROW 51000, 'Existem alocacoes sem turno associado a uma turma; corrija esses dados antes da migracao.', 1;

IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Alocacoes')
      AND name = N'Turno'
      AND is_nullable = 1
)
    ALTER TABLE dbo.Alocacoes ALTER COLUMN Turno NVARCHAR(40) NOT NULL;

IF COL_LENGTH(N'dbo.Alocacoes', N'DataAula') IS NULL
    ALTER TABLE dbo.Alocacoes ADD DataAula DATE NULL;
GO

IF OBJECT_ID(N'dbo.HorariosSlots', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HorariosSlots (
        Turno NVARCHAR(40) NOT NULL,
        Slot INT NOT NULL,
        Inicio TIME NOT NULL,
        Fim TIME NOT NULL,
        CONSTRAINT PK_HorariosSlots PRIMARY KEY (Turno, Slot),
        CONSTRAINT CK_HorariosSlots_Slot CHECK (Slot >= 0),
        CONSTRAINT CK_HorariosSlots_Periodo CHECK (Fim > Inicio)
    );
END;

IF OBJECT_ID(N'dbo.Equipamentos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Equipamentos (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Equipamentos_Id DEFAULT NEWID(),
        Nome NVARCHAR(100) NOT NULL,
        CONSTRAINT PK_Equipamentos PRIMARY KEY (Id)
    );
    CREATE UNIQUE INDEX IX_Equipamentos_Nome ON dbo.Equipamentos (Nome);
END;

IF OBJECT_ID(N'dbo.AmbienteEquipamentos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AmbienteEquipamentos (
        AmbienteId UNIQUEIDENTIFIER NOT NULL,
        EquipamentoId UNIQUEIDENTIFIER NOT NULL,
        CONSTRAINT PK_AmbienteEquipamentos PRIMARY KEY (AmbienteId, EquipamentoId),
        CONSTRAINT FK_AmbienteEquipamentos_Ambientes FOREIGN KEY (AmbienteId)
            REFERENCES dbo.Ambientes(Id) ON DELETE CASCADE,
        CONSTRAINT FK_AmbienteEquipamentos_Equipamentos FOREIGN KEY (EquipamentoId)
            REFERENCES dbo.Equipamentos(Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_AmbienteEquipamentos_EquipamentoId
        ON dbo.AmbienteEquipamentos (EquipamentoId);
END;

IF OBJECT_ID(N'dbo.UcEquipamentos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UcEquipamentos (
        UcId UNIQUEIDENTIFIER NOT NULL,
        EquipamentoId UNIQUEIDENTIFIER NOT NULL,
        CONSTRAINT PK_UcEquipamentos PRIMARY KEY (UcId, EquipamentoId),
        CONSTRAINT FK_UcEquipamentos_Ucs FOREIGN KEY (UcId)
            REFERENCES dbo.Ucs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_UcEquipamentos_Equipamentos FOREIGN KEY (EquipamentoId)
            REFERENCES dbo.Equipamentos(Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_UcEquipamentos_EquipamentoId
        ON dbo.UcEquipamentos (EquipamentoId);
END;
GO

IF COL_LENGTH(N'dbo.Ambientes', N'Equipamentos') IS NOT NULL
BEGIN
    INSERT INTO dbo.Equipamentos (Id, Nome)
    SELECT NEWID(), equipmentNames.Nome
    FROM (
        SELECT DISTINCT LTRIM(RTRIM(parts.value)) AS Nome
        FROM dbo.Ambientes AS a
        CROSS APPLY STRING_SPLIT(a.Equipamentos, N',') AS parts
        WHERE NULLIF(LTRIM(RTRIM(parts.value)), N'') IS NOT NULL
    ) AS equipmentNames
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.Equipamentos AS e WHERE e.Nome = equipmentNames.Nome
    );

    INSERT INTO dbo.AmbienteEquipamentos (AmbienteId, EquipamentoId)
    SELECT a.Id, e.Id
    FROM dbo.Ambientes AS a
    CROSS APPLY STRING_SPLIT(a.Equipamentos, N',') AS parts
    INNER JOIN dbo.Equipamentos AS e
        ON e.Nome = LTRIM(RTRIM(parts.value))
    WHERE NULLIF(LTRIM(RTRIM(parts.value)), N'') IS NOT NULL
      AND NOT EXISTS (
          SELECT 1
          FROM dbo.AmbienteEquipamentos AS ae
          WHERE ae.AmbienteId = a.Id AND ae.EquipamentoId = e.Id
      );
END;

DROP INDEX IF EXISTS ux_alocacao_ambiente_slot ON dbo.Alocacoes;
DROP INDEX IF EXISTS ux_alocacao_docente_slot ON dbo.Alocacoes;
DROP INDEX IF EXISTS ux_alocacao_turma_slot ON dbo.Alocacoes;
DROP INDEX IF EXISTS ux_alocacao_ambiente_slot_recorrente ON dbo.Alocacoes;
DROP INDEX IF EXISTS ux_alocacao_docente_slot_recorrente ON dbo.Alocacoes;
DROP INDEX IF EXISTS ux_alocacao_turma_slot_recorrente ON dbo.Alocacoes;

CREATE UNIQUE INDEX ux_alocacao_ambiente_slot
ON dbo.Alocacoes (AmbienteId, Turno, DataAula, Slot)
WHERE DataAula IS NOT NULL;
CREATE UNIQUE INDEX ux_alocacao_docente_slot
ON dbo.Alocacoes (DocenteId, Turno, DataAula, Slot)
WHERE DataAula IS NOT NULL;
CREATE UNIQUE INDEX ux_alocacao_turma_slot
ON dbo.Alocacoes (TurmaId, Turno, DataAula, Slot)
WHERE DataAula IS NOT NULL;
CREATE UNIQUE INDEX ux_alocacao_ambiente_slot_recorrente
ON dbo.Alocacoes (AmbienteId, Turno, DiaSemana, Slot)
WHERE DataAula IS NULL;
CREATE UNIQUE INDEX ux_alocacao_docente_slot_recorrente
ON dbo.Alocacoes (DocenteId, Turno, DiaSemana, Slot)
WHERE DataAula IS NULL;
CREATE UNIQUE INDEX ux_alocacao_turma_slot_recorrente
ON dbo.Alocacoes (TurmaId, Turno, DiaSemana, Slot)
WHERE DataAula IS NULL;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Alocacoes')
      AND name = N'IX_Alocacoes_TurmaId_DataAula'
)
    CREATE INDEX IX_Alocacoes_TurmaId_DataAula
        ON dbo.Alocacoes (TurmaId, DataAula);

COMMIT TRANSACTION;
GO
