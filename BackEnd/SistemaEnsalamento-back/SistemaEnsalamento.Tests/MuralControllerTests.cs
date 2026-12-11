using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Controllers;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Tests;

public class MuralControllerTests
{
    [Fact]
    public async Task GetGradePreservaIdsEAdaptaTurnoDiaEHorarioAoContratoDoMural()
    {
        await using var context = CreateContext();
        var curso = new Curso
        {
            Id = Guid.NewGuid(),
            Nome = "Automação",
            TipoOferta = "Técnico"
        };
        var turma = new Turma
        {
            Id = Guid.NewGuid(),
            CursoId = curso.Id,
            Codigo = "AUT-01",
            Turno = "Manhã",
            QtdAlunos = 20,
            Inicio = new DateOnly(2026, 3, 1),
            Fim = new DateOnly(2026, 12, 31),
            Curso = curso
        };
        var uc = new Uc
        {
            Id = Guid.NewGuid(),
            CursoId = curso.Id,
            Nome = "Programação",
            CargaHoraria = 60,
            TipoAmbienteRequerido = "Sala",
            Curso = curso
        };
        var docente = new Docente { Id = Guid.NewGuid(), Nome = "Ana", CargaMaximaSemanal = 20 };
        var ambiente = new Ambiente { Id = Guid.NewGuid(), Nome = "Sala 1", Tipo = "Sala", Capacidade = 30 };
        var alocacao = new Alocacao
        {
            Id = Guid.NewGuid(),
            TurmaId = turma.Id,
            UcId = uc.Id,
            DocenteId = docente.Id,
            AmbienteId = ambiente.Id,
            DiaSemana = "Segunda",
            Turno = "Manhã",
            Slot = 2,
            DataAula = new DateOnly(2026, 3, 16),
            Turma = turma,
            Uc = uc,
            Docente = docente,
            Ambiente = ambiente
        };

        context.AddRange(
            curso,
            turma,
            uc,
            docente,
            ambiente,
            new HorarioSlot
            {
                Turno = "Manhã",
                Slot = 2,
                Inicio = new TimeOnly(7, 30),
                Fim = new TimeOnly(9, 30)
            },
            alocacao);
        await context.SaveChangesAsync();

        var controller = new MuralController(context, null!, null!, null!);
        var result = Assert.IsType<OkObjectResult>(
            await controller.GetGrade(CancellationToken.None));
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(
            result.Value,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var allocation = document.RootElement[0];

        Assert.Equal(alocacao.Id.ToString(), allocation.GetProperty("id").GetString());
        Assert.Equal(alocacao.UcId.ToString(), allocation.GetProperty("unidadeCurricularId").GetString());
        Assert.Equal(1, allocation.GetProperty("turno").GetInt32());
        Assert.Equal(1, allocation.GetProperty("diaSemana").GetInt32());
        Assert.Equal("07:30 - 09:30 (Manhã)", allocation.GetProperty("horarioLabel").GetString());
    }

    private static SistemaEnsalamentoDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SistemaEnsalamentoDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new SistemaEnsalamentoDbContext(options);
    }
}
