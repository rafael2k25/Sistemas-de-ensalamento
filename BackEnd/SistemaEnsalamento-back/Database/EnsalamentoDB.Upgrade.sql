USE EnsalamentoDB;
GO

IF OBJECT_ID(N'dbo.HorariosSlots', N'U') IS NULL
BEGIN
    THROW 51001, N'A tabela dbo.HorariosSlots não existe. Verifique se o esquema do banco foi criado antes de executar esta atualização.', 1;
END
GO

-- Remove a coluna antiga do script enviado que não pertence ao modelo EF do projeto.
-- Os equipamentos continuam sendo gerenciados pelas tabelas AmbienteEquipamentos e UcEquipamentos.
IF COL_LENGTH(N'dbo.Ambientes', N'Equipamentos') IS NOT NULL
BEGIN
    ALTER TABLE dbo.Ambientes DROP COLUMN Equipamentos;
END
GO

-- Mantem horarios personalizados e instala somente os slots padrao ausentes.
IF NOT EXISTS (
    SELECT 1 FROM dbo.HorariosSlots
    WHERE Turno = N'Manhã' AND Slot = 0
)
    INSERT INTO dbo.HorariosSlots (Turno, Slot, Inicio, Fim)
    VALUES (N'Manhã', 0, '07:30', '09:30');

IF NOT EXISTS (
    SELECT 1 FROM dbo.HorariosSlots
    WHERE Turno = N'Manhã' AND Slot = 1
)
    INSERT INTO dbo.HorariosSlots (Turno, Slot, Inicio, Fim)
    VALUES (N'Manhã', 1, '09:45', '11:45');

IF NOT EXISTS (
    SELECT 1 FROM dbo.HorariosSlots
    WHERE Turno = N'Tarde' AND Slot = 0
)
    INSERT INTO dbo.HorariosSlots (Turno, Slot, Inicio, Fim)
    VALUES (N'Tarde', 0, '13:30', '15:30');

IF NOT EXISTS (
    SELECT 1 FROM dbo.HorariosSlots
    WHERE Turno = N'Tarde' AND Slot = 1
)
    INSERT INTO dbo.HorariosSlots (Turno, Slot, Inicio, Fim)
    VALUES (N'Tarde', 1, '15:45', '17:45');

IF NOT EXISTS (
    SELECT 1 FROM dbo.HorariosSlots
    WHERE Turno = N'Noite' AND Slot = 0
)
    INSERT INTO dbo.HorariosSlots (Turno, Slot, Inicio, Fim)
    VALUES (N'Noite', 0, '18:30', '20:15');

IF NOT EXISTS (
    SELECT 1 FROM dbo.HorariosSlots
    WHERE Turno = N'Noite' AND Slot = 1
)
    INSERT INTO dbo.HorariosSlots (Turno, Slot, Inicio, Fim)
    VALUES (N'Noite', 1, '20:30', '22:15');
GO

-- Garante regras de integridade que existem na base criada pelo projeto.
IF OBJECT_ID(N'dbo.Turmas', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1
       FROM sys.check_constraints
       WHERE parent_object_id = OBJECT_ID(N'dbo.Turmas')
         AND name = N'CK_Turmas_Periodo'
   )
BEGIN
    IF EXISTS (
        SELECT 1
        FROM dbo.Turmas
        WHERE Fim < Inicio
    )
        THROW 51002, N'Nao foi possivel adicionar CK_Turmas_Periodo: existem turmas com Fim anterior a Inicio.', 1;

    ALTER TABLE dbo.Turmas WITH CHECK
    ADD CONSTRAINT CK_Turmas_Periodo CHECK (Fim >= Inicio);
END
GO

IF OBJECT_ID(N'dbo.Docentes', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1
       FROM sys.check_constraints
       WHERE parent_object_id = OBJECT_ID(N'dbo.Docentes')
         AND name = N'CK_Docentes_CargaMaxima'
   )
BEGIN
    IF EXISTS (
        SELECT 1
        FROM dbo.Docentes
        WHERE CargaMaximaSemanal <= 0
    )
        THROW 51003, N'Nao foi possivel adicionar CK_Docentes_CargaMaxima: existem docentes com carga maxima invalida.', 1;

    ALTER TABLE dbo.Docentes WITH CHECK
    ADD CONSTRAINT CK_Docentes_CargaMaxima CHECK (CargaMaximaSemanal > 0);
END
GO

-- Garante a integridade da chave composta usada pela tabela de slots.
IF OBJECT_ID(N'dbo.Alocacoes', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1
       FROM sys.foreign_keys
       WHERE parent_object_id = OBJECT_ID(N'dbo.Alocacoes')
         AND name = N'FK_Alocacoes_HorariosSlots'
   )
BEGIN
    IF EXISTS (
        SELECT 1
        FROM dbo.Alocacoes AS a
        LEFT JOIN dbo.HorariosSlots AS h
            ON h.Turno = a.Turno
           AND h.Slot = a.Slot
        WHERE h.Turno IS NULL
    )
        THROW 51004, N'Nao foi possivel adicionar FK_Alocacoes_HorariosSlots: existem alocacoes sem um slot configurado.', 1;

    ALTER TABLE dbo.Alocacoes WITH CHECK
    ADD CONSTRAINT FK_Alocacoes_HorariosSlots
        FOREIGN KEY (Turno, Slot)
        REFERENCES dbo.HorariosSlots (Turno, Slot);
END
GO

-- Garante os indices exclusivos usados para evitar conflitos de alocacao.
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Alocacoes')
      AND name = N'ux_alocacao_ambiente_slot'
)
    CREATE UNIQUE INDEX ux_alocacao_ambiente_slot
    ON dbo.Alocacoes (AmbienteId, Turno, DataAula, Slot)
    WHERE DataAula IS NOT NULL;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Alocacoes')
      AND name = N'ux_alocacao_docente_slot'
)
    CREATE UNIQUE INDEX ux_alocacao_docente_slot
    ON dbo.Alocacoes (DocenteId, Turno, DataAula, Slot)
    WHERE DataAula IS NOT NULL;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Alocacoes')
      AND name = N'ux_alocacao_turma_slot'
)
    CREATE UNIQUE INDEX ux_alocacao_turma_slot
    ON dbo.Alocacoes (TurmaId, Turno, DataAula, Slot)
    WHERE DataAula IS NOT NULL;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Alocacoes')
      AND name = N'ux_alocacao_ambiente_slot_recorrente'
)
    CREATE UNIQUE INDEX ux_alocacao_ambiente_slot_recorrente
    ON dbo.Alocacoes (AmbienteId, Turno, DiaSemana, Slot)
    WHERE DataAula IS NULL;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Alocacoes')
      AND name = N'ux_alocacao_docente_slot_recorrente'
)
    CREATE UNIQUE INDEX ux_alocacao_docente_slot_recorrente
    ON dbo.Alocacoes (DocenteId, Turno, DiaSemana, Slot)
    WHERE DataAula IS NULL;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Alocacoes')
      AND name = N'ux_alocacao_turma_slot_recorrente'
)
    CREATE UNIQUE INDEX ux_alocacao_turma_slot_recorrente
    ON dbo.Alocacoes (TurmaId, Turno, DiaSemana, Slot)
    WHERE DataAula IS NULL;
GO

-- Indices complementares de consulta.
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Bloqueios')
      AND name = N'IX_Bloqueios_Ambiente_Periodo'
)
    CREATE INDEX IX_Bloqueios_Ambiente_Periodo
    ON dbo.Bloqueios (AmbienteId, Inicio, Fim);

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Alocacoes')
      AND name = N'IX_Alocacoes_AmbienteId'
)
    CREATE INDEX IX_Alocacoes_AmbienteId
    ON dbo.Alocacoes (AmbienteId);

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Alocacoes')
      AND name = N'IX_Alocacoes_Turno_Slot'
)
    CREATE INDEX IX_Alocacoes_Turno_Slot
    ON dbo.Alocacoes (Turno, Slot);
GO

SELECT Turno, Slot, Inicio, Fim
FROM dbo.HorariosSlots
ORDER BY Turno, Slot;
GO

PRINT 'Atualizacao do banco EnsalamentoDB concluida com sucesso!';
GO
