using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;
using SistemaEnsalamento.Services;

namespace SistemaEnsalamento.Tests;

public class AutoAlocacaoServiceTests
{
    [Fact]
    public async Task PreservaAulaExistenteEAlocaSomenteCargaRestante()
    {
        await using var context = CreateContext();
        var date = NextWeekday();
        var data = await SeedAsync(context, date, cargaHoraria: 2, slotCount: 2);
        var existingId = Guid.NewGuid();
        context.Alocacoes.Add(new Alocacao
        {
            Id = existingId,
            TurmaId = data.TurmaId,
            UcId = data.UcId,
            DocenteId = data.DocenteId,
            AmbienteId = data.AmbienteId,
            DiaSemana = "qualquer valor",
            Turno = "Manha",
            Slot = 0,
            DataAula = date
        });
        await context.SaveChangesAsync();

        var result = await new AutoAlocacaoService(context).SolveAsync(CancellationToken.None);

        var generated = Assert.Single(result.Alocacoes);
        Assert.Equal(1, generated.Slot);
        Assert.Equal(date, generated.DataAula);
        Assert.Equal(60, result.MinutosAlocados);
        Assert.Empty(result.Pendencias);
        Assert.Equal(existingId, await context.Alocacoes.Select(a => a.Id).SingleAsync());
    }

    [Fact]
    public async Task RespeitaConflitoGlobalDeDocenteEAmbienteEntreTurmas()
    {
        await using var context = CreateContext();
        var date = NextWeekday();
        var data = await SeedAsync(context, date, cargaHoraria: 1, slotCount: 1, cargaMaximaSemanal: 1);
        context.Turmas.Add(new Turma
        {
            Id = Guid.NewGuid(),
            CursoId = data.CursoId,
            Codigo = "AUTO-02",
            Turno = "Manha",
            QtdAlunos = 20,
            Inicio = date,
            Fim = date
        });
        await context.SaveChangesAsync();

        var result = await new AutoAlocacaoService(context).SolveAsync(CancellationToken.None);

        Assert.Single(result.Alocacoes);
        Assert.Equal(60, result.MinutosAlocados);
        Assert.Single(result.Pendencias);
        Assert.Equal(60, result.Pendencias[0].MinutosPendentes);
    }

    [Fact]
    public async Task DistribuiCargaEntreDocentesQuandoHaMaisDeUmaSolucaoViavel()
    {
        await using var context = CreateContext();
        var date = NextWeekday();
        var data = await SeedAsync(context, date, cargaHoraria: 1, slotCount: 2);
        context.Turmas.Add(new Turma
        {
            Id = Guid.NewGuid(),
            CursoId = data.CursoId,
            Codigo = "AUTO-02",
            Turno = "Manha",
            QtdAlunos = 20,
            Inicio = date,
            Fim = date
        });

        var secondTeacherId = Guid.NewGuid();
        context.Docentes.Add(new Docente
        {
            Id = secondTeacherId,
            Nome = "Instrutora",
            CargaMaximaSemanal = 40
        });
        context.Habilitacoes.Add(new Habilitacao { DocenteId = secondTeacherId, UcId = data.UcId });
        foreach (var day in new[] { "Segunda", "Terca", "Quarta", "Quinta", "Sexta" })
        {
            context.Disponibilidades.Add(new Disponibilidade
            {
                Id = Guid.NewGuid(),
                DocenteId = secondTeacherId,
                DiaSemana = day,
                Turno = "Manha"
            });
        }
        await context.SaveChangesAsync();

        var result = await new AutoAlocacaoService(context).SolveAsync(CancellationToken.None);

        Assert.Equal(2, result.Alocacoes.Count);
        Assert.Equal(2, result.Alocacoes.Select(a => a.DocenteId).Distinct().Count());
        Assert.Empty(result.Pendencias);
    }

    private static SistemaEnsalamentoDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SistemaEnsalamentoDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new SistemaEnsalamentoDbContext(options);
    }

    private static async Task<TestData> SeedAsync(
        SistemaEnsalamentoDbContext context,
        DateOnly date,
        int cargaHoraria,
        int slotCount,
        int cargaMaximaSemanal = 40)
    {
        var courseId = Guid.NewGuid();
        var turmaId = Guid.NewGuid();
        var ucId = Guid.NewGuid();
        var docenteId = Guid.NewGuid();
        var ambienteId = Guid.NewGuid();

        context.Cursos.Add(new Curso { Id = courseId, Nome = "Automacao", TipoOferta = "Tecnico" });
        context.Ucs.Add(new Uc
        {
            Id = ucId,
            CursoId = courseId,
            Nome = "Programacao de CLP",
            CargaHoraria = cargaHoraria,
            TipoAmbienteRequerido = "Laboratorio"
        });
        context.Turmas.Add(new Turma
        {
            Id = turmaId,
            CursoId = courseId,
            Codigo = "AUTO-01",
            Turno = "Manha",
            QtdAlunos = 20,
            Inicio = date,
            Fim = date
        });
        context.Docentes.Add(new Docente
        {
            Id = docenteId,
            Nome = "Instrutor",
            CargaMaximaSemanal = cargaMaximaSemanal
        });
        context.Ambientes.Add(new Ambiente
        {
            Id = ambienteId,
            Nome = "LAB 1",
            Tipo = "Laboratorio",
            Capacidade = 30
        });
        context.Habilitacoes.Add(new Habilitacao { DocenteId = docenteId, UcId = ucId });

        foreach (var day in new[] { "Segunda", "Terca", "Quarta", "Quinta", "Sexta" })
        {
            context.Disponibilidades.Add(new Disponibilidade
            {
                Id = Guid.NewGuid(),
                DocenteId = docenteId,
                DiaSemana = day,
                Turno = "Manha"
            });
        }

        for (var slot = 0; slot < slotCount; slot++)
        {
            context.HorariosSlots.Add(new HorarioSlot
            {
                Turno = "Manha",
                Slot = slot,
                Inicio = new TimeOnly(8 + slot, 0),
                Fim = new TimeOnly(9 + slot, 0)
            });
        }

        await context.SaveChangesAsync();
        return new TestData(courseId, turmaId, ucId, docenteId, ambienteId);
    }

    private static DateOnly NextWeekday()
    {
        var date = DateOnly.FromDateTime(DateTime.Today).AddDays(1);
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            date = date.AddDays(1);
        return date;
    }

    private sealed record TestData(
        Guid CursoId,
        Guid TurmaId,
        Guid UcId,
        Guid DocenteId,
        Guid AmbienteId);
}
