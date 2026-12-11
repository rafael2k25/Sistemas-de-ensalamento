using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;
using SistemaEnsalamento.Services;

namespace SistemaEnsalamento.Tests;

public class AlocacaoServiceTests
{
    [Fact]
    public async Task RejeitaAmbienteIncompativelComUc()
    {
        await using var context = CreateContext();
        var ids = await SeedEntitiesAsync(context);
        context.Ambientes.Add(new Ambiente
        {
            Id = Guid.NewGuid(),
            Nome = "Sala comum",
            Tipo = "Sala",
            Capacidade = 50
        });
        await context.SaveChangesAsync();

        var ambiente = await context.Ambientes.SingleAsync(a => a.Nome == "Sala comum");
        var errors = await new AlocacaoService(context)
            .ValidateAsync(CreateAlocacao(ids, ambiente.Id));

        Assert.Contains("AmbienteId", errors.Keys);
    }

    [Fact]
    public async Task RejeitaDocenteNaoHabilitado()
    {
        await using var context = CreateContext();
        var ids = await SeedEntitiesAsync(context);
        AddAvailability(context, ids.Docente);
        await context.SaveChangesAsync();

        var errors = await new AlocacaoService(context)
            .ValidateAsync(CreateAlocacao(ids, ids.Ambiente));

        Assert.Contains("DocenteId", errors.Keys);
        Assert.Equal("O docente não está habilitado para ministrar esta UC.", errors["DocenteId"]);
    }

    [Fact]
    public async Task AceitaAlocacaoQuandoTodasAsRegrasSaoAtendidas()
    {
        await using var context = CreateContext();
        var ids = await SeedEntitiesAsync(context);
        AddAvailability(context, ids.Docente);
        context.Habilitacoes.Add(new Habilitacao { DocenteId = ids.Docente, UcId = ids.Uc });
        await context.SaveChangesAsync();

        var errors = await new AlocacaoService(context)
            .ValidateAsync(CreateAlocacao(ids, ids.Ambiente));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task RejeitaConflitoDeHorarioEntreTurnosDiferentes()
    {
        await using var context = CreateContext();
        var ids = await SeedEntitiesAsync(context);
        AddAvailability(context, ids.Docente);
        context.Habilitacoes.Add(new Habilitacao { DocenteId = ids.Docente, UcId = ids.Uc });
        context.Alocacoes.Add(new Alocacao
        {
            Id = Guid.NewGuid(),
            TurmaId = Guid.NewGuid(),
            UcId = Guid.NewGuid(),
            DocenteId = Guid.NewGuid(),
            AmbienteId = ids.Ambiente,
            DiaSemana = "Segunda",
            Turno = "Tarde",
            Slot = 0,
            DataAula = new DateOnly(2026, 1, 5)
        });
        await context.SaveChangesAsync();

        var errors = await new AlocacaoService(context)
            .ValidateAsync(CreateAlocacao(ids, ids.Ambiente));

        Assert.Equal("O ambiente já está ocupado neste horário.", errors["AmbienteId"]);
    }

    [Fact]
    public async Task RejeitaConflitoComAlocacaoRecorrenteEntreTurnosDiferentes()
    {
        await using var context = CreateContext();
        var ids = await SeedEntitiesAsync(context);
        AddAvailability(context, ids.Docente);
        context.Habilitacoes.Add(new Habilitacao { DocenteId = ids.Docente, UcId = ids.Uc });
        context.Alocacoes.Add(new Alocacao
        {
            Id = Guid.NewGuid(),
            TurmaId = Guid.NewGuid(),
            UcId = Guid.NewGuid(),
            DocenteId = ids.Docente,
            AmbienteId = ids.Ambiente,
            DiaSemana = "Segunda",
            Turno = "Tarde",
            Slot = 0
        });
        await context.SaveChangesAsync();

        var errors = await new AlocacaoService(context)
            .ValidateAsync(CreateAlocacao(ids, ids.Ambiente));

        Assert.Equal("O docente já está ocupado neste horário.", errors["DocenteId"]);
        Assert.Equal("O ambiente já está ocupado neste horário.", errors["AmbienteId"]);
    }

    [Fact]
    public async Task RejeitaAulaDuranteBloqueioDoAmbiente()
    {
        await using var context = CreateContext();
        var ids = await SeedEntitiesAsync(context);
        AddAvailability(context, ids.Docente);
        context.Habilitacoes.Add(new Habilitacao { DocenteId = ids.Docente, UcId = ids.Uc });
        context.Bloqueios.Add(new Bloqueio
        {
            Id = Guid.NewGuid(),
            AmbienteId = ids.Ambiente,
            Inicio = new DateTime(2026, 1, 5, 8, 30, 0),
            Fim = new DateTime(2026, 1, 5, 8, 45, 0),
            Motivo = "Manutenção"
        });
        await context.SaveChangesAsync();

        var errors = await new AlocacaoService(context)
            .ValidateAsync(CreateAlocacao(ids, ids.Ambiente));

        Assert.Contains("bloqueado", errors["AmbienteId"]);
    }

    [Fact]
    public async Task RejeitaAmbienteSemEquipamentoExigido()
    {
        await using var context = CreateContext();
        var ids = await SeedEntitiesAsync(context);
        AddAvailability(context, ids.Docente);
        context.Habilitacoes.Add(new Habilitacao { DocenteId = ids.Docente, UcId = ids.Uc });
        var equipamentoId = Guid.NewGuid();
        context.Equipamentos.Add(new Equipamento { Id = equipamentoId, Nome = "Bancada CLP" });
        context.UcEquipamentos.Add(new UcEquipamento { UcId = ids.Uc, EquipamentoId = equipamentoId });
        await context.SaveChangesAsync();

        var errors = await new AlocacaoService(context)
            .ValidateAsync(CreateAlocacao(ids, ids.Ambiente));

        Assert.Contains("equipamentos exigidos", errors["AmbienteId"]);
    }

    [Fact]
    public async Task RejeitaExcessoDeCargaSemanalEmHoras()
    {
        await using var context = CreateContext();
        var ids = await SeedEntitiesAsync(context);
        AddAvailability(context, ids.Docente);
        context.Habilitacoes.Add(new Habilitacao { DocenteId = ids.Docente, UcId = ids.Uc });
        context.Docentes.Single(d => d.Id == ids.Docente).CargaMaximaSemanal = 1;
        context.Alocacoes.Add(new Alocacao
        {
            Id = Guid.NewGuid(),
            TurmaId = Guid.NewGuid(),
            UcId = Guid.NewGuid(),
            DocenteId = ids.Docente,
            AmbienteId = Guid.NewGuid(),
            DiaSemana = "Terca",
            Turno = "Manha",
            Slot = 0,
            DataAula = new DateOnly(2026, 1, 6)
        });
        await context.SaveChangesAsync();

        var errors = await new AlocacaoService(context)
            .ValidateAsync(CreateAlocacao(ids, ids.Ambiente));

        Assert.Contains("carga horária semanal máxima", errors["DocenteId"]);
    }

    [Fact]
    public async Task GeraAulasSemDuplicarSlotsEntreUcsEReconheceGradeExistente()
    {
        await using var context = CreateContext();
        var ids = await SeedEntitiesAsync(context, new DateOnly(2026, 1, 5), new DateOnly(2026, 1, 16));
        AddAvailability(context, ids.Docente);
        var segundaUcId = Guid.NewGuid();
        context.Ucs.Add(new Uc
        {
            Id = segundaUcId,
            CursoId = ids.Curso,
            Nome = "Eletricidade",
            CargaHoraria = 2,
            TipoAmbienteRequerido = "Laboratorio"
        });
        context.Habilitacoes.AddRange(
            new Habilitacao { DocenteId = ids.Docente, UcId = ids.Uc },
            new Habilitacao { DocenteId = ids.Docente, UcId = segundaUcId });
        await context.SaveChangesAsync();

        var service = new AlocacaoService(context);
        var result = await service.GenerateForTurmaAsync(ids.Turma);

        Assert.NotNull(result);
        Assert.Equal(4, result.Alocacoes.Count);
        Assert.Equal(
            result.Alocacoes.Count,
            result.Alocacoes
                .Select(a => new { a.AmbienteId, a.DataAula, a.Slot })
                .Distinct()
                .Count());

        context.Alocacoes.AddRange(result.Alocacoes);
        await context.SaveChangesAsync();

        var secondRun = await service.GenerateForTurmaAsync(ids.Turma);

        Assert.NotNull(secondRun);
        Assert.Empty(secondRun.Alocacoes);
        Assert.Empty(secondRun.Pendencias);
    }

    private static SistemaEnsalamentoDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SistemaEnsalamentoDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new SistemaEnsalamentoDbContext(options);
    }

    private static Alocacao CreateAlocacao(TestIds ids, Guid ambienteId) => new()
    {
        Id = Guid.NewGuid(),
        TurmaId = ids.Turma,
        UcId = ids.Uc,
        DocenteId = ids.Docente,
        AmbienteId = ambienteId,
        DiaSemana = "qualquer valor substituído pela data",
        Turno = "Manha",
        Slot = 0,
        DataAula = new DateOnly(2026, 1, 5)
    };

    private static void AddAvailability(SistemaEnsalamentoDbContext context, Guid docenteId)
    {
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
    }

    private static async Task<TestIds> SeedEntitiesAsync(
        SistemaEnsalamentoDbContext context,
        DateOnly? start = null,
        DateOnly? end = null)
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
            CargaHoraria = 2,
            TipoAmbienteRequerido = "Laboratorio"
        });
        context.Turmas.Add(new Turma
        {
            Id = turmaId,
            CursoId = courseId,
            Codigo = "AUTO-01",
            Turno = "Manha",
            QtdAlunos = 20,
            Inicio = start ?? new DateOnly(2026, 1, 5),
            Fim = end ?? new DateOnly(2026, 1, 16)
        });
        context.Docentes.Add(new Docente
        {
            Id = docenteId,
            Nome = "Instrutor",
            CargaMaximaSemanal = 40
        });
        context.Ambientes.Add(new Ambiente
        {
            Id = ambienteId,
            Nome = "LAB 1",
            Tipo = "Laboratorio",
            Capacidade = 30
        });

        context.HorariosSlots.AddRange(
            new HorarioSlot
            {
                Turno = "Manha",
                Slot = 0,
                Inicio = new TimeOnly(8, 0),
                Fim = new TimeOnly(9, 0)
            },
            new HorarioSlot
            {
                Turno = "Manha",
                Slot = 1,
                Inicio = new TimeOnly(9, 0),
                Fim = new TimeOnly(10, 0)
            },
            new HorarioSlot
            {
                Turno = "Tarde",
                Slot = 0,
                Inicio = new TimeOnly(8, 30),
                Fim = new TimeOnly(9, 30)
            });
        await context.SaveChangesAsync();

        return new TestIds(courseId, turmaId, ucId, docenteId, ambienteId);
    }

    private sealed record TestIds(Guid Curso, Guid Turma, Guid Uc, Guid Docente, Guid Ambiente);
}
