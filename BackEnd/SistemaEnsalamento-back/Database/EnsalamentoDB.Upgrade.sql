USE EnsalamentoDB;
GO

IF OBJECT_ID(N'dbo.HorariosSlots', N'U') IS NULL
BEGIN
    THROW 51001, N'A tabela dbo.HorariosSlots não existe. Verifique se o esquema do banco foi criado antes de executar esta atualização.', 1;
END
GO

-- Mantém horários personalizados; instala os padrões somente quando a tabela está vazia.
IF NOT EXISTS (SELECT 1 FROM dbo.HorariosSlots)
BEGIN
    INSERT INTO dbo.HorariosSlots (Turno, Slot, Inicio, Fim)
    VALUES
        (N'Manhã', 0, '07:30', '09:30'),
        (N'Manhã', 1, '09:45', '11:45'),
        (N'Tarde', 0, '13:30', '15:30'),
        (N'Tarde', 1, '15:45', '17:45'),
        (N'Noite', 0, '18:30', '20:15'),
        (N'Noite', 1, '20:30', '22:15');
END
GO

SELECT Turno, Slot, Inicio, Fim
FROM dbo.HorariosSlots
ORDER BY Turno, Slot;
GO
