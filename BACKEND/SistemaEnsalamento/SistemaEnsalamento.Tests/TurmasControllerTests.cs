using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Controllers;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Tests;

public class TurmasControllerTests
{
    [Fact]
    public async Task PostTurmaCriaTurmaComCursoETurnoConfigurados()
    {
        await using var context = CreateContext();
        var curso = new Curso
        {
            Id = Guid.NewGuid(),
            Nome = "Automação",
            TipoOferta = "Técnico"
        };
        context.Cursos.Add(curso);
        context.HorariosSlots.Add(new HorarioSlot
        {
            Turno = "Manha",
            Slot = 0,
            Inicio = new TimeOnly(8, 0),
            Fim = new TimeOnly(9, 0)
        });
        await context.SaveChangesAsync();

        var result = await new TurmasController(context).PostTurma(CreateTurma(curso.Id));

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        var turma = Assert.IsType<Turma>(created.Value);
        Assert.NotEqual(Guid.Empty, turma.Id);
        Assert.Matches(@"^AUTOMACA-\d{8}-001$", turma.Codigo);
        Assert.Single(await context.Turmas.ToListAsync());
    }

    [Fact]
    public async Task PostTurmaRejeitaPeriodoInvertido()
    {
        await using var context = CreateContext();
        var cursoId = Guid.NewGuid();
        context.Cursos.Add(new Curso { Id = cursoId, Nome = "Automação", TipoOferta = "Técnico" });
        context.HorariosSlots.Add(new HorarioSlot
        {
            Turno = "Manha",
            Slot = 0,
            Inicio = new TimeOnly(8, 0),
            Fim = new TimeOnly(9, 0)
        });
        await context.SaveChangesAsync();
        var turma = CreateTurma(cursoId);
        turma.Fim = turma.Inicio.AddDays(-1);

        var result = await new TurmasController(context).PostTurma(turma);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Empty(await context.Turmas.ToListAsync());
    }

    [Fact]
    public async Task PostTurmaGeraCodigosUnicosMesmoComCodigoRecebidoRepetido()
    {
        await using var context = CreateContext();
        var cursoId = Guid.NewGuid();
        context.Cursos.Add(new Curso { Id = cursoId, Nome = "Automação", TipoOferta = "Técnico" });
        context.HorariosSlots.Add(new HorarioSlot
        {
            Turno = "Manha",
            Slot = 0,
            Inicio = new TimeOnly(8, 0),
            Fim = new TimeOnly(9, 0)
        });
        await context.SaveChangesAsync();

        var controller = new TurmasController(context);
        var firstResult = await controller.PostTurma(CreateTurma(cursoId));
        var secondResult = await controller.PostTurma(CreateTurma(cursoId));

        var first = Assert.IsType<Turma>(Assert.IsType<CreatedAtActionResult>(firstResult.Result).Value);
        var second = Assert.IsType<Turma>(Assert.IsType<CreatedAtActionResult>(secondResult.Result).Value);
        Assert.NotEqual(first.Codigo, second.Codigo);
        Assert.Matches(@"^AUTOMACA-\d{8}-001$", first.Codigo);
        Assert.Matches(@"^AUTOMACA-\d{8}-002$", second.Codigo);
        Assert.Equal(2, await context.Turmas.CountAsync());
    }

    [Theory]
    [InlineData("Tarde")]
    [InlineData("Noite")]
    public async Task PostTurmaAceitaTurnosDaTardeENoiteQuandoConfigurados(string turno)
    {
        await using var context = CreateContext();
        var cursoId = Guid.NewGuid();
        context.Cursos.Add(new Curso { Id = cursoId, Nome = "Automação", TipoOferta = "Técnico" });
        context.HorariosSlots.Add(new HorarioSlot
        {
            Turno = turno,
            Slot = 0,
            Inicio = new TimeOnly(13, 0),
            Fim = new TimeOnly(14, 0)
        });
        await context.SaveChangesAsync();
        var turma = CreateTurma(cursoId);
        turma.Turno = turno;

        var result = await new TurmasController(context).PostTurma(turma);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(turno, Assert.IsType<Turma>(created.Value).Turno);
    }

    private static SistemaEnsalamentoDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SistemaEnsalamentoDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new SistemaEnsalamentoDbContext(options);
    }

    private static Turma CreateTurma(Guid cursoId) => new()
    {
        CursoId = cursoId,
        Codigo = "AUTO-01",
        Turno = "Manha",
        QtdAlunos = 20,
        Inicio = new DateOnly(2026, 1, 5),
        Fim = new DateOnly(2026, 1, 16)
    };
}
