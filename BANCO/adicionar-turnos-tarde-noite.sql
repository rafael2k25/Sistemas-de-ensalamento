USE EnsalamentoDB;
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.HorariosSlots', N'U') IS NULL
BEGIN
    ;THROW 51001, 'A tabela dbo.HorariosSlots nao existe. Execute primeiro a atualizacao do esquema.', 1;
END;

DECLARE @Slots TABLE (
    Turno NVARCHAR(40) NOT NULL,
    Slot INT NOT NULL,
    Inicio TIME NOT NULL,
    Fim TIME NOT NULL,
    PRIMARY KEY (Turno, Slot)
);

INSERT INTO @Slots (Turno, Slot, Inicio, Fim)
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
FROM @Slots AS slots
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.HorariosSlots AS existing
    WHERE existing.Turno = slots.Turno
      AND existing.Slot = slots.Slot
);

COMMIT TRANSACTION;
GO
