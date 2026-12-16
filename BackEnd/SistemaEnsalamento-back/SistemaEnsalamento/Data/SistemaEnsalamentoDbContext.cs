using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Data
{
    public class SistemaEnsalamentoDbContext : DbContext
    {
        public SistemaEnsalamentoDbContext(DbContextOptions<SistemaEnsalamentoDbContext> options)
            : base(options)
        {
        }

        public DbSet<Curso> Cursos => Set<Curso>();
        public DbSet<Uc> Ucs => Set<Uc>();
        public DbSet<Turma> Turmas => Set<Turma>();
        public DbSet<Docente> Docentes => Set<Docente>();
        public DbSet<Habilitacao> Habilitacoes => Set<Habilitacao>();
        public DbSet<Disponibilidade> Disponibilidades => Set<Disponibilidade>();
        public DbSet<Ambiente> Ambientes => Set<Ambiente>();
        public DbSet<Bloqueio> Bloqueios => Set<Bloqueio>();
        public DbSet<Alocacao> Alocacoes => Set<Alocacao>();
        public DbSet<Aviso> Avisos => Set<Aviso>();
        public DbSet<Notificacao> Notificacoes => Set<Notificacao>();
        public DbSet<Equipamento> Equipamentos => Set<Equipamento>();
        public DbSet<AmbienteEquipamento> AmbienteEquipamentos => Set<AmbienteEquipamento>();
        public DbSet<UcEquipamento> UcEquipamentos => Set<UcEquipamento>();
        public DbSet<HorarioSlot> HorariosSlots => Set<HorarioSlot>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Curso>(entity =>
            {
                entity.ToTable("Cursos");
                entity.HasKey(e => e.Id).HasName("PK_Cursos");
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.Nome).HasMaxLength(150).IsRequired();
                entity.Property(e => e.TipoOferta).HasMaxLength(40).IsRequired();
                entity.HasIndex(e => e.Nome).IsUnique().HasDatabaseName("IX_Cursos_Nome");
            });

            modelBuilder.Entity<Uc>(entity =>
            {
                entity.ToTable("Ucs", table => table.HasCheckConstraint("CK_Ucs_Carga", "[CargaHoraria] > 0"));
                entity.HasKey(e => e.Id).HasName("PK_Ucs");
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.Nome).HasMaxLength(150).IsRequired();
                entity.Property(e => e.TipoAmbienteRequerido).HasMaxLength(40).IsRequired();
                entity.HasIndex(e => new { e.CursoId, e.Nome }).IsUnique().HasDatabaseName("IX_Ucs_CursoId_Nome");
                entity.HasOne(e => e.Curso)
                    .WithMany(e => e.Ucs)
                    .HasForeignKey(e => e.CursoId)
                    .OnDelete(DeleteBehavior.NoAction)
                    .HasConstraintName("FK_Ucs_Cursos");
                entity.HasMany(e => e.EquipamentosRequeridos)
                    .WithOne(e => e.Uc)
                    .HasForeignKey(e => e.UcId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Turma>(entity =>
            {
                entity.ToTable("Turmas", table =>
                {
                    table.HasCheckConstraint("CK_Turmas_Alunos", "[QtdAlunos] > 0");
                    table.HasCheckConstraint("CK_Turmas_Periodo", "[Fim] >= [Inicio]");
                });
                entity.HasKey(e => e.Id).HasName("PK_Turmas");
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.Codigo).HasMaxLength(30).IsRequired();
                entity.Property(e => e.Turno).HasMaxLength(40).IsRequired();
                entity.Property(e => e.Inicio).HasColumnType("date");
                entity.Property(e => e.Fim).HasColumnType("date");
                entity.HasIndex(e => e.Codigo).IsUnique().HasDatabaseName("IX_Turmas_Codigo");
                entity.HasIndex(e => e.CursoId).HasDatabaseName("IX_Turmas_CursoId");
                entity.HasOne(e => e.Curso)
                    .WithMany(e => e.Turmas)
                    .HasForeignKey(e => e.CursoId)
                    .OnDelete(DeleteBehavior.NoAction)
                    .HasConstraintName("FK_Turmas_Cursos");
            });

            modelBuilder.Entity<Docente>(entity =>
            {
                entity.ToTable("Docentes", table =>
                    table.HasCheckConstraint("CK_Docentes_CargaMaxima", "[CargaMaximaSemanal] > 0"));
                entity.HasKey(e => e.Id).HasName("PK_Docentes");
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.Nome).HasMaxLength(150).IsRequired();
            });

            modelBuilder.Entity<Habilitacao>(entity =>
            {
                entity.ToTable("Habilitacoes");
                entity.HasKey(e => new { e.DocenteId, e.UcId }).HasName("PK_Habilitacoes");
                entity.HasIndex(e => e.UcId).HasDatabaseName("IX_Habilitacoes_UcId");
                entity.HasOne(e => e.Docente)
                    .WithMany(e => e.Habilitacoes)
                    .HasForeignKey(e => e.DocenteId)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_Habilitacoes_Docentes");
                entity.HasOne(e => e.Uc)
                    .WithMany(e => e.Habilitacoes)
                    .HasForeignKey(e => e.UcId)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_Habilitacoes_Ucs");
            });

            modelBuilder.Entity<Disponibilidade>(entity =>
            {
                entity.ToTable("Disponibilidades");
                entity.HasKey(e => e.Id).HasName("PK_Disponibilidades");
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.DiaSemana).HasMaxLength(40).IsRequired();
                entity.Property(e => e.Turno).HasMaxLength(40).IsRequired();
                entity.HasIndex(e => new { e.DocenteId, e.DiaSemana, e.Turno })
                    .IsUnique()
                    .HasDatabaseName("IX_Disponibilidades_Docente_Dia_Turno");
                entity.HasOne(e => e.Docente)
                    .WithMany(e => e.Disponibilidades)
                    .HasForeignKey(e => e.DocenteId)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_Disponibilidades_Docentes");
            });

            modelBuilder.Entity<Ambiente>(entity =>
            {
                entity.ToTable("Ambientes", table => table.HasCheckConstraint("CK_Ambientes_Capacidade", "[Capacidade] > 0"));
                entity.HasKey(e => e.Id).HasName("PK_Ambientes");
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.Nome).HasMaxLength(100).IsRequired();
                entity.Property(e => e.Tipo).HasMaxLength(40).IsRequired();
                entity.HasIndex(e => e.Nome).IsUnique().HasDatabaseName("IX_Ambientes_Nome");
                entity.HasMany(e => e.EquipamentosInstalados)
                    .WithOne(e => e.Ambiente)
                    .HasForeignKey(e => e.AmbienteId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Bloqueio>(entity =>
            {
                entity.ToTable("Bloqueios", table => table.HasCheckConstraint("CK_Bloqueios_Periodo", "[Fim] > [Inicio]"));
                entity.HasKey(e => e.Id).HasName("PK_Bloqueios");
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.Inicio).HasColumnType("datetime2");
                entity.Property(e => e.Fim).HasColumnType("datetime2");
                entity.Property(e => e.Motivo).HasMaxLength(200).IsRequired();
                entity.HasIndex(e => e.AmbienteId).HasDatabaseName("IX_Bloqueios_AmbienteId");
                entity.HasOne(e => e.Ambiente)
                    .WithMany(e => e.Bloqueios)
                    .HasForeignKey(e => e.AmbienteId)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_Bloqueios_Ambientes");
            });

            modelBuilder.Entity<Alocacao>(entity =>
            {
                entity.ToTable("Alocacoes", table => table.HasCheckConstraint("CK_Alocacoes_Slot", "[Slot] >= 0"));
                entity.HasKey(e => e.Id).HasName("PK_Alocacoes");
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.DiaSemana).HasMaxLength(40).IsRequired();
                entity.Property(e => e.Turno).HasMaxLength(40).IsRequired();
                entity.Property(e => e.DataAula).HasColumnType("date");
                entity.HasIndex(e => new { e.AmbienteId, e.Turno, e.DataAula, e.Slot })
                    .IsUnique().HasFilter("[DataAula] IS NOT NULL")
                    .HasDatabaseName("ux_alocacao_ambiente_slot");
                entity.HasIndex(e => new { e.DocenteId, e.Turno, e.DataAula, e.Slot })
                    .IsUnique().HasFilter("[DataAula] IS NOT NULL")
                    .HasDatabaseName("ux_alocacao_docente_slot");
                entity.HasIndex(e => new { e.TurmaId, e.Turno, e.DataAula, e.Slot })
                    .IsUnique().HasFilter("[DataAula] IS NOT NULL")
                    .HasDatabaseName("ux_alocacao_turma_slot");
                entity.HasIndex(e => new { e.AmbienteId, e.Turno, e.DiaSemana, e.Slot })
                    .IsUnique().HasFilter("[DataAula] IS NULL")
                    .HasDatabaseName("ux_alocacao_ambiente_slot_recorrente");
                entity.HasIndex(e => new { e.DocenteId, e.Turno, e.DiaSemana, e.Slot })
                    .IsUnique().HasFilter("[DataAula] IS NULL")
                    .HasDatabaseName("ux_alocacao_docente_slot_recorrente");
                entity.HasIndex(e => new { e.TurmaId, e.Turno, e.DiaSemana, e.Slot })
                    .IsUnique().HasFilter("[DataAula] IS NULL")
                    .HasDatabaseName("ux_alocacao_turma_slot_recorrente");
                entity.HasIndex(e => new { e.TurmaId, e.DataAula })
                    .HasDatabaseName("IX_Alocacoes_TurmaId_DataAula");
                entity.HasIndex(e => e.UcId).HasDatabaseName("IX_Alocacoes_UcId");
                entity.HasIndex(e => e.DocenteId).HasDatabaseName("IX_Alocacoes_DocenteId");
                entity.HasIndex(e => e.TurmaId).HasDatabaseName("IX_Alocacoes_TurmaId");
                entity.HasOne(e => e.Turma)
                    .WithMany(e => e.Alocacoes)
                    .HasForeignKey(e => e.TurmaId)
                    .OnDelete(DeleteBehavior.NoAction)
                    .HasConstraintName("FK_Alocacoes_Turmas");
                entity.HasOne(e => e.Uc)
                    .WithMany(e => e.Alocacoes)
                    .HasForeignKey(e => e.UcId)
                    .OnDelete(DeleteBehavior.NoAction)
                    .HasConstraintName("FK_Alocacoes_Ucs");
                entity.HasOne(e => e.Docente)
                    .WithMany(e => e.Alocacoes)
                    .HasForeignKey(e => e.DocenteId)
                    .OnDelete(DeleteBehavior.NoAction)
                    .HasConstraintName("FK_Alocacoes_Docentes");
                entity.HasOne(e => e.Ambiente)
                    .WithMany(e => e.Alocacoes)
                    .HasForeignKey(e => e.AmbienteId)
                    .OnDelete(DeleteBehavior.NoAction)
                    .HasConstraintName("FK_Alocacoes_Ambientes");
            });

            modelBuilder.Entity<Aviso>(entity =>
            {
                entity.ToTable("Avisos");
                entity.HasKey(e => e.Id).HasName("PK_Avisos");
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.Tipo).HasMaxLength(40).IsRequired();
                entity.Property(e => e.Mensagem).HasMaxLength(500).IsRequired();
                entity.Property(e => e.CriadoEm).HasColumnType("datetime2");
                entity.HasIndex(e => e.CriadoEm).HasDatabaseName("IX_Avisos_CriadoEm");
                entity.HasIndex(e => e.AlocacaoId).HasDatabaseName("IX_Avisos_AlocacaoId");
                entity.HasOne(e => e.Alocacao)
                    .WithMany(e => e.Avisos)
                    .HasForeignKey(e => e.AlocacaoId)
                    .OnDelete(DeleteBehavior.SetNull)
                    .HasConstraintName("FK_Avisos_Alocacoes");
            });

            modelBuilder.Entity<Notificacao>(entity =>
            {
                entity.ToTable("Notificacoes");
                entity.HasKey(e => e.Id).HasName("PK_Notificacoes");
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.Canal).HasMaxLength(40).IsRequired();
                entity.Property(e => e.Status).HasMaxLength(40).IsRequired();
                entity.HasIndex(e => new { e.Status, e.Canal }).HasDatabaseName("IX_Notificacoes_Status_Canal");
                entity.HasIndex(e => e.AvisoId).HasDatabaseName("IX_Notificacoes_AvisoId");
                entity.HasOne(e => e.Aviso)
                    .WithMany(e => e.Notificacoes)
                    .HasForeignKey(e => e.AvisoId)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_Notificacoes_Avisos");
            });

            modelBuilder.Entity<Equipamento>(entity =>
            {
                entity.ToTable("Equipamentos");
                entity.HasKey(e => e.Id).HasName("PK_Equipamentos");
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.Nome).HasMaxLength(100).IsRequired();
                entity.HasIndex(e => e.Nome).IsUnique().HasDatabaseName("IX_Equipamentos_Nome");
            });

            modelBuilder.Entity<AmbienteEquipamento>(entity =>
            {
                entity.ToTable("AmbienteEquipamentos");
                entity.HasKey(e => new { e.AmbienteId, e.EquipamentoId }).HasName("PK_AmbienteEquipamentos");
                entity.HasIndex(e => e.EquipamentoId).HasDatabaseName("IX_AmbienteEquipamentos_EquipamentoId");
                entity.HasOne(e => e.Ambiente)
                    .WithMany(e => e.EquipamentosInstalados)
                    .HasForeignKey(e => e.AmbienteId)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_AmbienteEquipamentos_Ambientes");
                entity.HasOne(e => e.Equipamento)
                    .WithMany(e => e.Ambientes)
                    .HasForeignKey(e => e.EquipamentoId)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_AmbienteEquipamentos_Equipamentos");
            });

            modelBuilder.Entity<UcEquipamento>(entity =>
            {
                entity.ToTable("UcEquipamentos");
                entity.HasKey(e => new { e.UcId, e.EquipamentoId }).HasName("PK_UcEquipamentos");
                entity.HasIndex(e => e.EquipamentoId).HasDatabaseName("IX_UcEquipamentos_EquipamentoId");
                entity.HasOne(e => e.Uc)
                    .WithMany(e => e.EquipamentosRequeridos)
                    .HasForeignKey(e => e.UcId)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_UcEquipamentos_Ucs");
                entity.HasOne(e => e.Equipamento)
                    .WithMany(e => e.Ucs)
                    .HasForeignKey(e => e.EquipamentoId)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_UcEquipamentos_Equipamentos");
            });

            modelBuilder.Entity<HorarioSlot>(entity =>
            {
                entity.ToTable("HorariosSlots", table =>
                {
                    table.HasCheckConstraint("CK_HorariosSlots_Slot", "[Slot] >= 0");
                    table.HasCheckConstraint("CK_HorariosSlots_Periodo", "[Fim] > [Inicio]");
                });
                entity.HasKey(e => new { e.Turno, e.Slot }).HasName("PK_HorariosSlots");
                entity.Property(e => e.Turno).HasMaxLength(40).IsRequired();
                entity.Property(e => e.Inicio).HasColumnType("time");
                entity.Property(e => e.Fim).HasColumnType("time");
            });
        }
    }
}