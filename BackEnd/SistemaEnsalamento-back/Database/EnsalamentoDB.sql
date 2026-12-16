IF DB_ID(N'EnsalamentoDB') IS NULL
BEGIN
    CREATE DATABASE EnsalamentoDB;
END
GO

USE EnsalamentoDB;
GO

IF OBJECT_ID(N'dbo.Cursos', N'U') IS NOT NULL
BEGIN
    THROW 51000, N'EnsalamentoDB já possui o esquema. Para atualizar um banco existente, execute EnsalamentoDB.Upgrade.sql.', 1;
END
GO

CREATE TABLE dbo.Cursos (
    Id UNIQUEIDENTIFIER NOT NULL,
    Nome NVARCHAR(150) NOT NULL,
    TipoOferta NVARCHAR(40) NOT NULL,
    CONSTRAINT PK_Cursos PRIMARY KEY (Id)
);
GO

CREATE UNIQUE INDEX IX_Cursos_Nome ON dbo.Cursos (Nome);
GO

CREATE TABLE dbo.Ucs (
    Id UNIQUEIDENTIFIER NOT NULL,
    CursoId UNIQUEIDENTIFIER NOT NULL,
    Nome NVARCHAR(150) NOT NULL,
    CargaHoraria INT NOT NULL,
    TipoAmbienteRequerido NVARCHAR(40) NOT NULL,
    CONSTRAINT PK_Ucs PRIMARY KEY (Id),
    CONSTRAINT FK_Ucs_Cursos FOREIGN KEY (CursoId)
        REFERENCES dbo.Cursos(Id) ON DELETE NO ACTION,
    CONSTRAINT CK_Ucs_Carga CHECK (CargaHoraria > 0)
);
GO

CREATE UNIQUE INDEX IX_Ucs_CursoId_Nome ON dbo.Ucs (CursoId, Nome);
GO

CREATE TABLE dbo.Turmas (
    Id UNIQUEIDENTIFIER NOT NULL,
    CursoId UNIQUEIDENTIFIER NOT NULL,
    Codigo NVARCHAR(30) NOT NULL,
    Turno NVARCHAR(40) NOT NULL,
    QtdAlunos INT NOT NULL,
    Inicio DATE NOT NULL,
    Fim DATE NOT NULL,
    CONSTRAINT PK_Turmas PRIMARY KEY (Id),
    CONSTRAINT FK_Turmas_Cursos FOREIGN KEY (CursoId)
        REFERENCES dbo.Cursos(Id) ON DELETE NO ACTION,
    CONSTRAINT CK_Turmas_Alunos CHECK (QtdAlunos > 0),
    CONSTRAINT CK_Turmas_Periodo CHECK (Fim >= Inicio)
);
GO

CREATE UNIQUE INDEX IX_Turmas_Codigo ON dbo.Turmas (Codigo);
CREATE INDEX IX_Turmas_CursoId ON dbo.Turmas (CursoId);
GO

CREATE TABLE dbo.Docentes (
    Id UNIQUEIDENTIFIER NOT NULL,
    Nome NVARCHAR(150) NOT NULL,
    CargaMaximaSemanal INT NOT NULL,
    CONSTRAINT PK_Docentes PRIMARY KEY (Id),
    CONSTRAINT CK_Docentes_CargaMaxima CHECK (CargaMaximaSemanal > 0)
);
GO

CREATE TABLE dbo.Habilitacoes (
    DocenteId UNIQUEIDENTIFIER NOT NULL,
    UcId UNIQUEIDENTIFIER NOT NULL,
    CONSTRAINT PK_Habilitacoes PRIMARY KEY (DocenteId, UcId),
    CONSTRAINT FK_Habilitacoes_Docentes FOREIGN KEY (DocenteId)
        REFERENCES dbo.Docentes(Id) ON DELETE CASCADE,
    CONSTRAINT FK_Habilitacoes_Ucs FOREIGN KEY (UcId)
        REFERENCES dbo.Ucs(Id) ON DELETE CASCADE
);
GO

CREATE INDEX IX_Habilitacoes_UcId ON dbo.Habilitacoes (UcId);
GO

CREATE TABLE dbo.Disponibilidades (
    Id UNIQUEIDENTIFIER NOT NULL,
    DocenteId UNIQUEIDENTIFIER NOT NULL,
    DiaSemana NVARCHAR(40) NOT NULL,
    Turno NVARCHAR(40) NOT NULL,
    CONSTRAINT PK_Disponibilidades PRIMARY KEY (Id),
    CONSTRAINT FK_Disponibilidades_Docentes FOREIGN KEY (DocenteId)
        REFERENCES dbo.Docentes(Id) ON DELETE CASCADE
);
GO

CREATE UNIQUE INDEX IX_Disponibilidades_Docente_Dia_Turno
ON dbo.Disponibilidades (DocenteId, DiaSemana, Turno);
GO

CREATE TABLE dbo.Ambientes (
    Id UNIQUEIDENTIFIER NOT NULL,
    Nome NVARCHAR(100) NOT NULL,
    Tipo NVARCHAR(40) NOT NULL,
    Capacidade INT NOT NULL,
    CONSTRAINT PK_Ambientes PRIMARY KEY (Id),
    CONSTRAINT CK_Ambientes_Capacidade CHECK (Capacidade > 0)
);
GO

CREATE UNIQUE INDEX IX_Ambientes_Nome ON dbo.Ambientes (Nome);
GO

CREATE TABLE dbo.Equipamentos (
    Id UNIQUEIDENTIFIER NOT NULL,
    Nome NVARCHAR(100) NOT NULL,
    CONSTRAINT PK_Equipamentos PRIMARY KEY (Id)
);
GO

CREATE UNIQUE INDEX IX_Equipamentos_Nome ON dbo.Equipamentos (Nome);
GO

CREATE TABLE dbo.AmbienteEquipamentos (
    AmbienteId UNIQUEIDENTIFIER NOT NULL,
    EquipamentoId UNIQUEIDENTIFIER NOT NULL,
    CONSTRAINT PK_AmbienteEquipamentos PRIMARY KEY (AmbienteId, EquipamentoId),
    CONSTRAINT FK_AmbienteEquipamentos_Ambientes FOREIGN KEY (AmbienteId)
        REFERENCES dbo.Ambientes(Id) ON DELETE CASCADE,
    CONSTRAINT FK_AmbienteEquipamentos_Equipamentos FOREIGN KEY (EquipamentoId)
        REFERENCES dbo.Equipamentos(Id) ON DELETE CASCADE
);
GO

CREATE INDEX IX_AmbienteEquipamentos_EquipamentoId
ON dbo.AmbienteEquipamentos (EquipamentoId);
GO

CREATE TABLE dbo.UcEquipamentos (
    UcId UNIQUEIDENTIFIER NOT NULL,
    EquipamentoId UNIQUEIDENTIFIER NOT NULL,
    CONSTRAINT PK_UcEquipamentos PRIMARY KEY (UcId, EquipamentoId),
    CONSTRAINT FK_UcEquipamentos_Ucs FOREIGN KEY (UcId)
        REFERENCES dbo.Ucs(Id) ON DELETE CASCADE,
    CONSTRAINT FK_UcEquipamentos_Equipamentos FOREIGN KEY (EquipamentoId)
        REFERENCES dbo.Equipamentos(Id) ON DELETE CASCADE
);
GO

CREATE INDEX IX_UcEquipamentos_EquipamentoId
ON dbo.UcEquipamentos (EquipamentoId);
GO

CREATE TABLE dbo.Bloqueios (
    Id UNIQUEIDENTIFIER NOT NULL,
    AmbienteId UNIQUEIDENTIFIER NOT NULL,
    Inicio DATETIME2 NOT NULL,
    Fim DATETIME2 NOT NULL,
    Motivo NVARCHAR(200) NOT NULL,
    CONSTRAINT PK_Bloqueios PRIMARY KEY (Id),
    CONSTRAINT FK_Bloqueios_Ambientes FOREIGN KEY (AmbienteId)
        REFERENCES dbo.Ambientes(Id) ON DELETE CASCADE,
    CONSTRAINT CK_Bloqueios_Periodo CHECK (Fim > Inicio)
);
GO

CREATE INDEX IX_Bloqueios_AmbienteId ON dbo.Bloqueios (AmbienteId);
GO

CREATE TABLE dbo.HorariosSlots (
    Turno NVARCHAR(40) NOT NULL,
    Slot INT NOT NULL,
    Inicio TIME NOT NULL,
    Fim TIME NOT NULL,
    CONSTRAINT PK_HorariosSlots PRIMARY KEY (Turno, Slot),
    CONSTRAINT CK_HorariosSlots_Slot CHECK (Slot >= 0),
    CONSTRAINT CK_HorariosSlots_Periodo CHECK (Fim > Inicio)
);
GO

INSERT INTO dbo.HorariosSlots (Turno, Slot, Inicio, Fim)
VALUES
    (N'Manhã', 0, '07:30', '09:30'),
    (N'Manhã', 1, '09:45', '11:45'),
    (N'Tarde', 0, '13:30', '15:30'),
    (N'Tarde', 1, '15:45', '17:45'),
    (N'Noite', 0, '18:30', '20:15'),
    (N'Noite', 1, '20:30', '22:15');
GO

CREATE TABLE dbo.Alocacoes (
    Id UNIQUEIDENTIFIER NOT NULL,
    TurmaId UNIQUEIDENTIFIER NOT NULL,
    UcId UNIQUEIDENTIFIER NOT NULL,
    DocenteId UNIQUEIDENTIFIER NOT NULL,
    AmbienteId UNIQUEIDENTIFIER NOT NULL,
    DiaSemana NVARCHAR(40) NOT NULL,
    Turno NVARCHAR(40) NOT NULL,
    Slot INT NOT NULL,
    DataAula DATE NULL,
    CONSTRAINT PK_Alocacoes PRIMARY KEY (Id),
    CONSTRAINT FK_Alocacoes_Turmas FOREIGN KEY (TurmaId)
        REFERENCES dbo.Turmas(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Alocacoes_Ucs FOREIGN KEY (UcId)
        REFERENCES dbo.Ucs(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Alocacoes_Docentes FOREIGN KEY (DocenteId)
        REFERENCES dbo.Docentes(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Alocacoes_Ambientes FOREIGN KEY (AmbienteId)
        REFERENCES dbo.Ambientes(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Alocacoes_HorariosSlots FOREIGN KEY (Turno, Slot)
        REFERENCES dbo.HorariosSlots(Turno, Slot),
    CONSTRAINT CK_Alocacoes_Slot CHECK (Slot >= 0)
);
GO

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
GO

CREATE INDEX IX_Alocacoes_UcId ON dbo.Alocacoes (UcId);
CREATE INDEX IX_Alocacoes_DocenteId ON dbo.Alocacoes (DocenteId);
CREATE INDEX IX_Alocacoes_TurmaId ON dbo.Alocacoes (TurmaId);
CREATE INDEX IX_Alocacoes_AmbienteId ON dbo.Alocacoes (AmbienteId);
CREATE INDEX IX_Alocacoes_Turno_Slot ON dbo.Alocacoes (Turno, Slot);
CREATE INDEX IX_Alocacoes_TurmaId_DataAula ON dbo.Alocacoes (TurmaId, DataAula);
GO

CREATE TABLE dbo.Avisos (
    Id UNIQUEIDENTIFIER NOT NULL,
    AlocacaoId UNIQUEIDENTIFIER NULL,
    Tipo NVARCHAR(40) NOT NULL,
    Mensagem NVARCHAR(500) NOT NULL,
    CriadoEm DATETIME2 NOT NULL,
    CONSTRAINT PK_Avisos PRIMARY KEY (Id),
    CONSTRAINT FK_Avisos_Alocacoes FOREIGN KEY (AlocacaoId)
        REFERENCES dbo.Alocacoes(Id) ON DELETE SET NULL
);
GO

CREATE INDEX IX_Avisos_CriadoEm ON dbo.Avisos (CriadoEm);
CREATE INDEX IX_Avisos_AlocacaoId ON dbo.Avisos (AlocacaoId);
GO

CREATE TABLE dbo.Notificacoes (
    Id UNIQUEIDENTIFIER NOT NULL,
    AvisoId UNIQUEIDENTIFIER NOT NULL,
    Canal NVARCHAR(40) NOT NULL,
    Status NVARCHAR(40) NOT NULL,
    CONSTRAINT PK_Notificacoes PRIMARY KEY (Id),
    CONSTRAINT FK_Notificacoes_Avisos FOREIGN KEY (AvisoId)
        REFERENCES dbo.Avisos(Id) ON DELETE CASCADE
);
GO

CREATE INDEX IX_Notificacoes_Status_Canal
ON dbo.Notificacoes (Status, Canal);
CREATE INDEX IX_Notificacoes_AvisoId
ON dbo.Notificacoes (AvisoId);
GO
