using System;
using Agendamentos.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using NpgsqlTypes;

#nullable disable

namespace Agendamentos.Api.Data.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261020210746_AddPendingSignup")]
    partial class AddPendingSignup
    {
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
#pragma warning disable 612, 618
            modelBuilder
                .HasAnnotation("ProductVersion", "10.0.11")
                .HasAnnotation("Relational:MaxIdentifierLength", 63);

            NpgsqlModelBuilderExtensions.HasPostgresExtension(modelBuilder, "btree_gist");
            NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

            modelBuilder.Entity("Agendamentos.Api.Accounts.AccountLink", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid?>("CompanyInvitationId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("ExpiresAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Purpose")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<string>("SecurityStamp")
                        .IsRequired()
                        .HasMaxLength(256)
                        .HasColumnType("character varying(256)");

                    b.Property<string>("TokenHash")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<DateTime?>("UsedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("CompanyInvitationId");

                    b.HasIndex("ExpiresAt");

                    b.HasIndex("TokenHash")
                        .IsUnique();

                    b.HasIndex("UserId");

                    b.ToTable("AccountLinks");
                });

            modelBuilder.Entity("Agendamentos.Api.Accounts.AccountMessageAttempt", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid?>("AccountLinkId")
                        .HasColumnType("uuid");

                    b.Property<string>("FailureCode")
                        .HasMaxLength(60)
                        .HasColumnType("character varying(60)");

                    b.Property<DateTime?>("FinishedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<int>("Generation")
                        .HasColumnType("integer");

                    b.Property<Guid>("JobId")
                        .HasColumnType("uuid");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)");

                    b.Property<string>("Outcome")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<string>("ProviderMessageId")
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)");

                    b.Property<DateTime>("ReservedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.HasKey("Id");

                    b.HasIndex("AccountLinkId")
                        .IsUnique();

                    b.HasIndex("JobId", "Generation")
                        .IsUnique();

                    b.HasIndex("JobId", "Kind");

                    b.ToTable("AccountMessageAttempts", null, t =>
                        {
                            t.HasCheckConstraint("CK_AccountMessageAttempt_Generation", "\"Generation\" BETWEEN 1 AND 3");

                            t.HasCheckConstraint("CK_AccountMessageAttempt_LinkKind", "(\"Kind\" IN ('SenhaAlterada','AvisoCadastroExistente') AND \"AccountLinkId\" IS NULL) OR (\"Kind\" IN ('VerificacaoEmail','RecuperacaoSenha','ConfirmacaoCadastro') AND \"AccountLinkId\" IS NOT NULL)");

                            t.HasCheckConstraint("CK_AccountMessageAttempt_Outcome", "\"Outcome\" IN ('Reservada','Aceita','Capturada','Falhou','Ambigua','Substituida')");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Accounts.AccountMessageCapture", b =>
                {
                    b.Property<Guid>("AttemptId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("CapturedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.HasKey("AttemptId");

                    b.ToTable("AccountMessageCaptures", (string)null);
                });

            modelBuilder.Entity("Agendamentos.Api.Accounts.AccountMessageJob", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<int>("AttemptCount")
                        .HasColumnType("integer");

                    b.Property<DateTime>("CreatedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid?>("CurrentAttemptId")
                        .HasColumnType("uuid");

                    b.Property<string>("FailureCode")
                        .HasMaxLength(60)
                        .HasColumnType("character varying(60)");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)");

                    b.Property<DateTime?>("LeaseUntilUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTime>("NextAttemptAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTime?>("SentAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Status")
                        .IsConcurrencyToken()
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("CurrentAttemptId", "Id");

                    b.HasIndex("Status", "NextAttemptAtUtc");

                    b.HasIndex("UserId", "Kind")
                        .IsUnique()
                        .HasFilter("\"Status\" = 'Queued'");

                    b.HasIndex("UserId", "Kind", "CreatedAtUtc");

                    b.ToTable("AccountMessageJobs", null, t =>
                        {
                            t.HasCheckConstraint("CK_AccountMessageJob_Budget", "\"AttemptCount\" BETWEEN 0 AND 3");

                            t.HasCheckConstraint("CK_AccountMessageJob_Kind", "\"Kind\" IN ('VerificacaoEmail','RecuperacaoSenha','SenhaAlterada','ConfirmacaoCadastro','AvisoCadastroExistente')");

                            t.HasCheckConstraint("CK_AccountMessageJob_Lease", "(\"Status\" = 'Sending' AND \"CurrentAttemptId\" IS NOT NULL AND \"LeaseUntilUtc\" IS NOT NULL) OR (\"Status\" <> 'Sending' AND \"CurrentAttemptId\" IS NULL AND \"LeaseUntilUtc\" IS NULL)");

                            t.HasCheckConstraint("CK_AccountMessageJob_Status", "\"Status\" IN ('Queued','Sending','Sent','Captured','Failed','Cancelled')");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Accounts.AuditEvent", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<string>("Action")
                        .IsRequired()
                        .HasMaxLength(80)
                        .HasColumnType("character varying(80)");

                    b.Property<Guid?>("ActorId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("EmpresaId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("OccurredAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Reason")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)");

                    b.Property<Guid?>("ResourceId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("OccurredAt");

                    b.HasIndex("ResourceId");

                    b.HasIndex("EmpresaId", "OccurredAt");

                    b.ToTable("AuditEvents");
                });

            modelBuilder.Entity("Agendamentos.Api.Accounts.BrowserSession", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<DateTime>("ExpiresAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTime?>("RevokedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("SecurityStamp")
                        .IsRequired()
                        .HasMaxLength(256)
                        .HasColumnType("character varying(256)");

                    b.Property<string>("TokenHash")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("ExpiresAt");

                    b.HasIndex("TokenHash")
                        .IsUnique();

                    b.HasIndex("UserId");

                    b.ToTable("BrowserSessions");
                });

            modelBuilder.Entity("Agendamentos.Api.Communications.LocalInboxEntry", b =>
                {
                    b.Property<Guid>("JobId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("CapturedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.HasKey("JobId");

                    b.ToTable("LocalInboxEntries", (string)null);
                });

            modelBuilder.Entity("Agendamentos.Api.Communications.NotificationJob", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<int>("AttemptCount")
                        .HasColumnType("integer");

                    b.Property<string>("Body")
                        .IsRequired()
                        .HasMaxLength(12000)
                        .HasColumnType("character varying(12000)");

                    b.Property<Guid?>("BookingId")
                        .HasColumnType("uuid");

                    b.Property<DateTime?>("BookingStartsAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTime?>("CapturedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid?>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("CreatedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("CustomerId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("DueAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("FailureCode")
                        .HasMaxLength(60)
                        .HasColumnType("character varying(60)");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)");

                    b.Property<int>("ManualRetryCount")
                        .HasColumnType("integer");

                    b.Property<DateTime>("NextAttemptAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid?>("PersonalOwnerId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("ProposalId")
                        .HasColumnType("uuid");

                    b.Property<string>("RecipientEmail")
                        .IsRequired()
                        .HasMaxLength(256)
                        .HasColumnType("character varying(256)");

                    b.Property<Guid?>("SeriesId")
                        .HasColumnType("uuid");

                    b.Property<string>("Status")
                        .IsConcurrencyToken()
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<string>("Subject")
                        .IsRequired()
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)");

                    b.HasKey("Id");

                    b.HasIndex("ProposalId");

                    b.HasIndex("BookingId", "Status");

                    b.HasIndex("CompanyId", "CreatedAtUtc");

                    b.HasIndex("CustomerId", "Status");

                    b.HasIndex("PersonalOwnerId", "CreatedAtUtc");

                    b.HasIndex("SeriesId", "Status");

                    b.HasIndex("Status", "NextAttemptAtUtc");

                    b.ToTable("NotificationJobs", null, t =>
                        {
                            t.HasCheckConstraint("CK_NotificationJob_Attempts", "\"AttemptCount\" >= 0 AND \"ManualRetryCount\" >= 0");

                            t.HasCheckConstraint("CK_NotificationJob_BookingTime", "(\"BookingId\" IS NOT NULL AND \"BookingStartsAtUtc\" IS NOT NULL) OR (\"SeriesId\" IS NOT NULL AND \"BookingStartsAtUtc\" IS NULL)");

                            t.HasCheckConstraint("CK_NotificationJob_Kind", "\"Kind\" IN ('Confirmation','SeriesConfirmation','Reminder24Hours','Reminder1Hour','Rescheduled','ChangeProposed','Cancelled')");

                            t.HasCheckConstraint("CK_NotificationJob_Owner", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");

                            t.HasCheckConstraint("CK_NotificationJob_Proposal", "(\"Kind\" = 'ChangeProposed' AND \"ProposalId\" IS NOT NULL) OR (\"Kind\" <> 'ChangeProposed' AND \"ProposalId\" IS NULL)");

                            t.HasCheckConstraint("CK_NotificationJob_Source", "num_nonnulls(\"BookingId\", \"SeriesId\") = 1");

                            t.HasCheckConstraint("CK_NotificationJob_Status", "\"Status\" IN ('Queued','Captured','Failed','Cancelled')");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.CompanyInvitation", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("CreatedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTime>("ExpiresAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("InviteeId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("ReplacesInvitationId")
                        .HasColumnType("uuid");

                    b.Property<DateTime?>("ResolvedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Role")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<string>("Status")
                        .IsConcurrencyToken()
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.HasKey("Id");

                    b.HasIndex("InviteeId");

                    b.HasIndex("ReplacesInvitationId");

                    b.HasIndex("CompanyId", "InviteeId", "Status");

                    b.ToTable("ConvitesEmpresa", null, t =>
                        {
                            t.HasCheckConstraint("CK_ConviteEmpresa_Validade", "\"CreatedAtUtc\" < \"ExpiresAtUtc\"");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.ContractedPeriod", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<int>("DayOfWeek")
                        .HasColumnType("integer");

                    b.Property<TimeOnly>("EndsAt")
                        .HasColumnType("time without time zone");

                    b.Property<Guid>("InvitationId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("SpaceId")
                        .HasColumnType("uuid");

                    b.Property<TimeOnly>("StartsAt")
                        .HasColumnType("time without time zone");

                    b.HasKey("Id");

                    b.HasIndex("InvitationId");

                    b.HasIndex("SpaceId", "DayOfWeek", "StartsAt");

                    b.ToTable("PeriodosContratados", null, t =>
                        {
                            t.HasCheckConstraint("CK_PeriodoContratado_Dia", "\"DayOfWeek\" BETWEEN 0 AND 6");

                            t.HasCheckConstraint("CK_PeriodoContratado_Horas", "\"StartsAt\" < \"EndsAt\"");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.Empresa", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<bool>("AllowCustomerOverlap")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(false);

                    b.Property<bool>("AssinaturaAtiva")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(false);

                    b.Property<int>("CancellationNoticeHours")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("integer")
                        .HasDefaultValue(12);

                    b.Property<int>("LimiteEspacos")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("integer")
                        .HasDefaultValue(5);

                    b.Property<string>("ModoCatalogo")
                        .IsRequired()
                        .ValueGeneratedOnAdd()
                        .HasMaxLength(30)
                        .HasColumnType("character varying(30)")
                        .HasDefaultValue("Centralizado");

                    b.Property<string>("Nome")
                        .IsRequired()
                        .HasMaxLength(150)
                        .HasColumnType("character varying(150)");

                    b.Property<bool>("PilotoAtivo")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(false);

                    b.Property<Guid>("ProprietarioId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("ProprietarioId");

                    b.ToTable("Empresas", null, t =>
                        {
                            t.HasCheckConstraint("CK_Empresa_LimiteEspacos", "\"LimiteEspacos\" IN (5, 10, 20)");

                            t.HasCheckConstraint("CK_Empresa_ModoCatalogo", "\"ModoCatalogo\" IN ('Centralizado', 'PorProfissional')");

                            t.HasCheckConstraint("CK_Empresa_Nome", "length(btrim(\"Nome\")) > 0");

                            t.HasCheckConstraint("CK_Empresa_PrazoCancelamento", "\"CancellationNoticeHours\" BETWEEN 0 AND 168");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.EspacoEmpresa", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<bool>("Ativo")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(true);

                    b.Property<Guid>("EmpresaId")
                        .HasColumnType("uuid");

                    b.Property<string>("Nome")
                        .IsRequired()
                        .HasMaxLength(150)
                        .HasColumnType("character varying(150)");

                    b.HasKey("Id");

                    b.HasIndex("EmpresaId", "Ativo");

                    b.ToTable("EspacosEmpresa", null, t =>
                        {
                            t.HasCheckConstraint("CK_EspacoEmpresa_Nome", "length(btrim(\"Nome\")) > 0");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.MembershipExitRequest", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<DateTime?>("CompletedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTime?>("DecidedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid?>("DecidedById")
                        .HasColumnType("uuid");

                    b.Property<DateOnly>("DesiredExitDate")
                        .HasColumnType("date");

                    b.Property<Guid>("MembershipId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("RequestedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Status")
                        .IsConcurrencyToken()
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.HasKey("Id");

                    b.HasIndex("DecidedById");

                    b.HasIndex("MembershipId")
                        .IsUnique()
                        .HasFilter("\"Status\" IN ('Pending', 'Approved')");

                    b.ToTable("SolicitacoesSaidaVinculo", null, t =>
                        {
                            t.HasCheckConstraint("CK_SaidaVinculo_Estado", "(\"Status\" = 'Pending' AND \"DecidedAtUtc\" IS NULL AND \"DecidedById\" IS NULL AND \"CompletedAtUtc\" IS NULL) OR (\"Status\" IN ('Approved', 'Declined') AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND \"CompletedAtUtc\" IS NULL) OR (\"Status\" = 'Completed' AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND \"CompletedAtUtc\" IS NOT NULL)");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.PermissaoVinculo", b =>
                {
                    b.Property<Guid>("VinculoId")
                        .HasColumnType("uuid");

                    b.Property<string>("Funcao")
                        .HasMaxLength(60)
                        .HasColumnType("character varying(60)");

                    b.Property<DateTime>("ConcedidaEm")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("ConcedidaPorId")
                        .HasColumnType("uuid");

                    b.Property<bool>("Permitida")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(true);

                    b.HasKey("VinculoId", "Funcao");

                    b.HasIndex("ConcedidaPorId");

                    b.ToTable("PermissoesVinculo", (string)null);
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.VinculoEmpresa", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid?>("AcceptedInvitationId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("EmpresaId")
                        .HasColumnType("uuid");

                    b.Property<string>("Estado")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<string>("Papel")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<Guid>("UsuarioId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("AcceptedInvitationId");

                    b.HasIndex("UsuarioId");

                    b.HasIndex("EmpresaId", "UsuarioId")
                        .IsUnique();

                    b.ToTable("VinculosEmpresa", (string)null);
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.BookingChangeProposal", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid>("BookingId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("CreatedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("CustomerId")
                        .HasColumnType("uuid");

                    b.Property<DateOnly>("Date")
                        .HasColumnType("date");

                    b.Property<DateTime?>("DecidedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<TimeOnly>("EndTime")
                        .HasColumnType("time without time zone");

                    b.Property<DateTime>("EndsAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTime>("ExpiresAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("IdentityCustomerId")
                        .HasColumnType("uuid");

                    b.Property<DateOnly>("OriginalDate")
                        .HasColumnType("date");

                    b.Property<TimeOnly>("OriginalEndTime")
                        .HasColumnType("time without time zone");

                    b.Property<DateTime>("OriginalEndsAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("OriginalProfessionalId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("OriginalSpaceId")
                        .HasColumnType("uuid");

                    b.Property<TimeOnly>("OriginalStartTime")
                        .HasColumnType("time without time zone");

                    b.Property<DateTime>("OriginalStartsAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid?>("PersonalOwnerId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("ProfessionalId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("SpaceId")
                        .HasColumnType("uuid");

                    b.Property<TimeOnly>("StartTime")
                        .HasColumnType("time without time zone");

                    b.Property<DateTime>("StartsAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Status")
                        .IsConcurrencyToken()
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<NpgsqlRange<DateTime>>("TimeRange")
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("tstzrange")
                        .HasComputedColumnSql("tstzrange(\"StartsAtUtc\", \"EndsAtUtc\", '[)')", true);

                    b.HasKey("Id");

                    b.HasIndex("BookingId")
                        .IsUnique()
                        .HasFilter("\"Status\" = 'Pending'");

                    b.HasIndex("CustomerId");

                    b.HasIndex("IdentityCustomerId");

                    b.HasIndex("OriginalProfessionalId");

                    b.HasIndex("OriginalSpaceId");

                    b.HasIndex("ProfessionalId");

                    b.HasIndex("SpaceId");

                    b.HasIndex("CompanyId", "CreatedAtUtc");

                    b.HasIndex("PersonalOwnerId", "CreatedAtUtc");

                    b.HasIndex("Status", "ExpiresAtUtc");

                    b.ToTable("PropostasMudancaAtendimento", null, t =>
                        {
                            t.HasCheckConstraint("CK_PropostaAtendimento_Dono", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");

                            t.HasCheckConstraint("CK_PropostaAtendimento_Espaco", "(\"CompanyId\" IS NULL AND \"SpaceId\" IS NULL AND \"PersonalOwnerId\" = \"ProfessionalId\") OR (\"CompanyId\" IS NOT NULL AND \"SpaceId\" IS NOT NULL)");

                            t.HasCheckConstraint("CK_PropostaAtendimento_Origem", "(\"CompanyId\" IS NULL AND \"OriginalSpaceId\" IS NULL AND \"PersonalOwnerId\" = \"OriginalProfessionalId\") OR (\"CompanyId\" IS NOT NULL AND \"OriginalSpaceId\" IS NOT NULL)");

                            t.HasCheckConstraint("CK_PropostaAtendimento_Periodo", "\"StartsAtUtc\" < \"EndsAtUtc\" AND \"StartTime\" < \"EndTime\"");

                            t.HasCheckConstraint("CK_PropostaAtendimento_Status", "\"Status\" IN ('Pending','Accepted','Rejected','Expired','Invalidated')");

                            t.HasCheckConstraint("CK_PropostaAtendimento_Validade", "\"CreatedAtUtc\" < \"ExpiresAtUtc\" AND \"ExpiresAtUtc\" <= \"StartsAtUtc\" AND \"ExpiresAtUtc\" <= \"OriginalStartsAtUtc\"");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.CompanyBookingExceptionDecision", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<bool>("ActedAsOwner")
                        .HasColumnType("boolean");

                    b.Property<bool>("ActedAsProfessional")
                        .HasColumnType("boolean");

                    b.Property<Guid?>("ActorId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("CausalAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid?>("CommandId")
                        .HasColumnType("uuid");

                    b.Property<string>("FactsDigest")
                        .IsRequired()
                        .HasColumnType("character(64)");

                    b.Property<string>("FromStatus")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<Guid?>("ObservedCurrentInvitationId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("ObservedIdentityReviewId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("ObservedMembershipId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("ObservedOwnerId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("ObservedRootInvitationId")
                        .HasColumnType("uuid");

                    b.Property<string>("PayloadHash")
                        .HasColumnType("character(64)");

                    b.Property<Guid>("ProposalId")
                        .HasColumnType("uuid");

                    b.Property<string>("ReasonCode")
                        .HasMaxLength(48)
                        .HasColumnType("character varying(48)");

                    b.Property<DateTime>("RecordedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("ToStatus")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<Guid?>("TriggeredByDecisionId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("ObservedCurrentInvitationId");

                    b.HasIndex("ObservedIdentityReviewId");

                    b.HasIndex("ObservedMembershipId");

                    b.HasIndex("ObservedOwnerId");

                    b.HasIndex("ObservedRootInvitationId");

                    b.HasIndex("ProposalId")
                        .IsUnique()
                        .HasFilter("\"Kind\" IN ('Decline','Withdraw','Expire','Invalidate','Effectivate')");

                    b.HasIndex("TriggeredByDecisionId");

                    b.HasIndex("ActorId", "CommandId")
                        .IsUnique()
                        .HasFilter("\"CommandId\" IS NOT NULL");

                    b.HasIndex("ProposalId", "Kind")
                        .IsUnique()
                        .HasFilter("\"Kind\" IN ('Create','AcceptProfessional','AcceptCompany','Effectivate')");

                    b.ToTable("DecisoesExcecaoAgenda", null, t =>
                        {
                            t.HasCheckConstraint("CK_DecisaoExcecao_Comando", "(\"Kind\" IN ('Create','AcceptProfessional','AcceptCompany','Decline','Withdraw') AND\n  \"ActorId\" IS NOT NULL AND \"CommandId\" IS NOT NULL AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"PayloadHash\" IS NOT NULL)\nOR (\"Kind\" = 'Expire' AND \"ActorId\" IS NULL AND \"CommandId\" IS NULL AND \"PayloadHash\" IS NULL\n  AND NOT \"ActedAsProfessional\" AND NOT \"ActedAsOwner\")\nOR (\"Kind\" IN ('Invalidate','Effectivate') AND \"ActorId\" IS NOT NULL AND \"CommandId\" IS NULL AND \"PayloadHash\" IS NULL)");

                            t.HasCheckConstraint("CK_DecisaoExcecao_Digest", "\"FactsDigest\" ~ '^[0-9A-F]{64}$' AND (\"PayloadHash\" IS NULL OR \"PayloadHash\" ~ '^[0-9A-F]{64}$')");

                            t.HasCheckConstraint("CK_DecisaoExcecao_Efetivacao", "(\"Kind\" = 'Effectivate' AND \"TriggeredByDecisionId\" IS NOT NULL) OR (\"Kind\" <> 'Effectivate' AND \"TriggeredByDecisionId\" IS NULL)");

                            t.HasCheckConstraint("CK_DecisaoExcecao_Estados", "\"FromStatus\" IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner') AND \"ToStatus\" IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner','Effective','Declined','Withdrawn','Expired','Invalidated')");

                            t.HasCheckConstraint("CK_DecisaoExcecao_Identidade", "\"Kind\" = 'Create' OR \"ObservedIdentityReviewId\" IS NULL");

                            t.HasCheckConstraint("CK_DecisaoExcecao_Lado", "(\"Kind\" <> 'AcceptProfessional' OR \"ActedAsProfessional\") AND (\"Kind\" <> 'AcceptCompany' OR (\"ActedAsOwner\" AND \"ObservedOwnerId\" IS NOT NULL AND \"ObservedOwnerId\" = \"ActorId\"))");

                            t.HasCheckConstraint("CK_DecisaoExcecao_Motivo", "(\"Kind\" = 'Invalidate' AND \"ReasonCode\" IS NOT NULL AND \"ReasonCode\" IN ('PROPRIETARIO_ALTERADO','IDENTIDADE_CLIENTE_ALTERADA','ACORDO_ALTERADO','PROFISSIONAL_INDISPONIVEL','SAIDA_APROVADA')) OR (\"Kind\" <> 'Invalidate' AND \"ReasonCode\" IS NULL)");

                            t.HasCheckConstraint("CK_DecisaoExcecao_Observacoes", "\"Kind\" NOT IN ('Create','AcceptProfessional','AcceptCompany','Decline','Withdraw','Effectivate')\nOR (\"ObservedOwnerId\" IS NOT NULL AND \"ObservedMembershipId\" IS NOT NULL\n  AND \"ObservedCurrentInvitationId\" IS NOT NULL AND \"ObservedRootInvitationId\" IS NOT NULL)");

                            t.HasCheckConstraint("CK_DecisaoExcecao_Parte", "\"Kind\" NOT IN ('Decline','Withdraw','Invalidate') OR \"ActedAsProfessional\" OR \"ActedAsOwner\"");

                            t.HasCheckConstraint("CK_DecisaoExcecao_Tempo", "\"CausalAtUtc\" <= \"RecordedAtUtc\" AND (\"Kind\" = 'Expire' OR \"CausalAtUtc\" = \"RecordedAtUtc\")");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.CompanyBookingExceptionProposal", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid?>("BookingId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<bool>("ConfirmSimultaneous")
                        .HasColumnType("boolean");

                    b.Property<string>("ContractVersion")
                        .IsRequired()
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)");

                    b.Property<DateTime>("CreatedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("CreatedById")
                        .HasColumnType("uuid");

                    b.Property<Guid>("CurrentInvitationId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("CustomerId")
                        .HasColumnType("uuid");

                    b.Property<DateOnly>("Date")
                        .HasColumnType("date");

                    b.Property<int>("DurationMinutes")
                        .HasColumnType("integer");

                    b.Property<TimeOnly>("EndTime")
                        .HasColumnType("time without time zone");

                    b.Property<DateTime>("EndsAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("FactsDigest")
                        .IsRequired()
                        .HasColumnType("character(64)");

                    b.Property<string>("FinancialTermsState")
                        .IsRequired()
                        .HasMaxLength(16)
                        .HasColumnType("character varying(16)");

                    b.Property<Guid>("IdentityCustomerId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("MembershipId")
                        .HasColumnType("uuid");

                    b.Property<DateTime?>("OwnerAcceptedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("OwnerIdAtCreation")
                        .HasColumnType("uuid");

                    b.Property<string>("PreviewDigest")
                        .IsRequired()
                        .HasColumnType("character(64)");

                    b.Property<decimal>("Price")
                        .HasPrecision(12, 2)
                        .HasColumnType("numeric(12,2)");

                    b.Property<DateTime?>("ProfessionalAcceptedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("ProfessionalId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("RootInvitationId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("ServiceId")
                        .HasColumnType("uuid");

                    b.Property<string>("ServiceName")
                        .IsRequired()
                        .HasMaxLength(150)
                        .HasColumnType("character varying(150)");

                    b.Property<Guid>("SpaceId")
                        .HasColumnType("uuid");

                    b.Property<TimeOnly>("StartTime")
                        .HasColumnType("time without time zone");

                    b.Property<DateTime>("StartsAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Status")
                        .IsConcurrencyToken()
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<DateTime?>("TerminalAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTime?>("TerminalCausalAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("TerminalReason")
                        .HasMaxLength(48)
                        .HasColumnType("character varying(48)");

                    b.Property<string>("TimeZoneId")
                        .IsRequired()
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)");

                    b.HasKey("Id");

                    b.HasIndex("BookingId")
                        .IsUnique()
                        .HasFilter("\"BookingId\" IS NOT NULL");

                    b.HasIndex("CreatedById");

                    b.HasIndex("CurrentInvitationId");

                    b.HasIndex("CustomerId");

                    b.HasIndex("IdentityCustomerId");

                    b.HasIndex("MembershipId");

                    b.HasIndex("OwnerIdAtCreation");

                    b.HasIndex("RootInvitationId");

                    b.HasIndex("ServiceId");

                    b.HasIndex("SpaceId");

                    b.HasIndex("StartsAtUtc")
                        .HasFilter("\"Status\" IN ('AwaitingBoth','AwaitingProfessional','AwaitingOwner')");

                    b.HasIndex("CompanyId", "Status", "StartsAtUtc");

                    b.HasIndex("ProfessionalId", "Status", "StartsAtUtc");

                    b.ToTable("PropostasExcecaoAgenda", null, t =>
                        {
                            t.HasCheckConstraint("CK_ExcecaoAgenda_Aceites", "(\"ProfessionalAcceptedAtUtc\" IS NULL OR (\"ProfessionalAcceptedAtUtc\" >= \"CreatedAtUtc\" AND \"ProfessionalAcceptedAtUtc\" < \"StartsAtUtc\")) AND (\"OwnerAcceptedAtUtc\" IS NULL OR (\"OwnerAcceptedAtUtc\" >= \"CreatedAtUtc\" AND \"OwnerAcceptedAtUtc\" < \"StartsAtUtc\"))");

                            t.HasCheckConstraint("CK_ExcecaoAgenda_Contrato", "\"ContractVersion\" = 'm2-write-v0.4' AND \"FinancialTermsState\" IN ('Known','Unknown') AND length(btrim(\"TimeZoneId\")) > 0");

                            t.HasCheckConstraint("CK_ExcecaoAgenda_Digest", "\"PreviewDigest\" ~ '^[0-9A-F]{64}$' AND \"FactsDigest\" ~ '^[0-9A-F]{64}$'");

                            t.HasCheckConstraint("CK_ExcecaoAgenda_Estado", "(\"Status\" = 'AwaitingBoth' AND \"ProfessionalAcceptedAtUtc\" IS NULL AND \"OwnerAcceptedAtUtc\" IS NULL\n  AND \"TerminalAtUtc\" IS NULL AND \"TerminalCausalAtUtc\" IS NULL AND \"TerminalReason\" IS NULL AND \"BookingId\" IS NULL)\nOR (\"Status\" = 'AwaitingProfessional' AND \"ProfessionalAcceptedAtUtc\" IS NULL AND \"OwnerAcceptedAtUtc\" IS NOT NULL\n  AND \"TerminalAtUtc\" IS NULL AND \"TerminalCausalAtUtc\" IS NULL AND \"TerminalReason\" IS NULL AND \"BookingId\" IS NULL)\nOR (\"Status\" = 'AwaitingOwner' AND \"ProfessionalAcceptedAtUtc\" IS NOT NULL AND \"OwnerAcceptedAtUtc\" IS NULL\n  AND \"TerminalAtUtc\" IS NULL AND \"TerminalCausalAtUtc\" IS NULL AND \"TerminalReason\" IS NULL AND \"BookingId\" IS NULL)\nOR (\"Status\" = 'Effective' AND \"ProfessionalAcceptedAtUtc\" IS NOT NULL AND \"OwnerAcceptedAtUtc\" IS NOT NULL\n  AND \"BookingId\" IS NOT NULL AND \"TerminalAtUtc\" IS NOT NULL AND \"TerminalCausalAtUtc\" IS NOT NULL\n  AND \"TerminalReason\" IS NULL AND \"TerminalAtUtc\" = \"TerminalCausalAtUtc\"\n  AND \"TerminalAtUtc\" = greatest(\"ProfessionalAcceptedAtUtc\", \"OwnerAcceptedAtUtc\"))\nOR (\"Status\" IN ('Declined','Withdrawn','Expired','Invalidated') AND \"BookingId\" IS NULL\n  AND \"TerminalAtUtc\" IS NOT NULL AND \"TerminalCausalAtUtc\" IS NOT NULL\n  AND NOT (\"ProfessionalAcceptedAtUtc\" IS NOT NULL AND \"OwnerAcceptedAtUtc\" IS NOT NULL)\n  AND ((\"Status\" = 'Invalidated' AND \"TerminalReason\" IS NOT NULL AND \"TerminalReason\" IN ('PROPRIETARIO_ALTERADO','IDENTIDADE_CLIENTE_ALTERADA','ACORDO_ALTERADO','PROFISSIONAL_INDISPONIVEL','SAIDA_APROVADA'))\n    OR (\"Status\" <> 'Invalidated' AND \"TerminalReason\" IS NULL)))");

                            t.HasCheckConstraint("CK_ExcecaoAgenda_Id", "\"Id\" <> '00000000-0000-0000-0000-000000000000'::uuid");

                            t.HasCheckConstraint("CK_ExcecaoAgenda_Intervalo", "\"StartsAtUtc\" < \"EndsAtUtc\" AND \"StartTime\" < \"EndTime\" AND \"CreatedAtUtc\" < \"StartsAtUtc\"");

                            t.HasCheckConstraint("CK_ExcecaoAgenda_Servico", "\"DurationMinutes\" BETWEEN 1 AND 1439 AND \"Price\" >= 0 AND length(btrim(\"ServiceName\")) > 0");

                            t.HasCheckConstraint("CK_ExcecaoAgenda_Terminal", "\"TerminalAtUtc\" IS NULL OR (\"TerminalAtUtc\" >= \"CreatedAtUtc\" AND\n  ((\"Status\" = 'Expired' AND \"TerminalCausalAtUtc\" = \"StartsAtUtc\" AND \"TerminalAtUtc\" >= \"StartsAtUtc\")\n   OR (\"Status\" <> 'Expired' AND \"TerminalCausalAtUtc\" = \"TerminalAtUtc\" AND \"TerminalAtUtc\" < \"StartsAtUtc\")))");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.ContextBooking", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<bool>("AllowCustomerOverlap")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(false);

                    b.Property<string>("CancellationNote")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)");

                    b.Property<DateTime?>("CancelledAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<bool>("CancelledByCustomer")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(false);

                    b.Property<Guid?>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("CreatedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("CustomerId")
                        .HasColumnType("uuid");

                    b.Property<string>("CustomerLinkHash")
                        .IsConcurrencyToken()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<DateOnly>("Date")
                        .HasColumnType("date");

                    b.Property<int>("DurationMinutes")
                        .HasColumnType("integer");

                    b.Property<TimeOnly>("EndTime")
                        .HasColumnType("time without time zone");

                    b.Property<DateTime>("EndsAtUtc")
                        .IsConcurrencyToken()
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("IdentityCustomerId")
                        .HasColumnType("uuid");

                    b.Property<bool?>("LateCancellation")
                        .HasColumnType("boolean");

                    b.Property<Guid?>("PersonalOwnerId")
                        .HasColumnType("uuid");

                    b.Property<decimal>("Price")
                        .HasPrecision(12, 2)
                        .HasColumnType("numeric(12,2)");

                    b.Property<Guid>("ProfessionalId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("SeriesId")
                        .HasColumnType("uuid");

                    b.Property<int?>("SeriesIndex")
                        .HasColumnType("integer");

                    b.Property<Guid>("ServiceId")
                        .HasColumnType("uuid");

                    b.Property<string>("ServiceName")
                        .IsRequired()
                        .HasMaxLength(150)
                        .HasColumnType("character varying(150)");

                    b.Property<Guid?>("SpaceId")
                        .HasColumnType("uuid");

                    b.Property<TimeOnly>("StartTime")
                        .HasColumnType("time without time zone");

                    b.Property<DateTime>("StartsAtUtc")
                        .IsConcurrencyToken()
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Status")
                        .IsConcurrencyToken()
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<NpgsqlRange<DateTime>>("TimeRange")
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("tstzrange")
                        .HasComputedColumnSql("tstzrange(\"StartsAtUtc\", \"EndsAtUtc\", '[)')", true);

                    b.HasKey("Id");

                    b.HasIndex("CustomerId");

                    b.HasIndex("CustomerLinkHash")
                        .IsUnique()
                        .HasFilter("\"CustomerLinkHash\" IS NOT NULL");

                    b.HasIndex("IdentityCustomerId");

                    b.HasIndex("ProfessionalId");

                    b.HasIndex("ServiceId");

                    b.HasIndex("SpaceId");

                    b.HasIndex("CompanyId", "Date");

                    b.HasIndex("SeriesId", "SeriesIndex")
                        .IsUnique()
                        .HasFilter("\"SeriesId\" IS NOT NULL");

                    b.HasIndex("CompanyId", "CustomerId", "Date");

                    b.HasIndex("PersonalOwnerId", "Date", "Status");

                    b.ToTable("AgendamentosContextuais", null, t =>
                        {
                            t.HasCheckConstraint("CK_AgendamentoContextual_Dono", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");

                            t.HasCheckConstraint("CK_AgendamentoContextual_Duracao", "\"DurationMinutes\" BETWEEN 1 AND 1439");

                            t.HasCheckConstraint("CK_AgendamentoContextual_Espaco", "(\"CompanyId\" IS NULL AND \"SpaceId\" IS NULL AND \"PersonalOwnerId\" = \"ProfessionalId\") OR (\"CompanyId\" IS NOT NULL AND \"SpaceId\" IS NOT NULL)");

                            t.HasCheckConstraint("CK_AgendamentoContextual_Periodo", "\"StartsAtUtc\" < \"EndsAtUtc\" AND \"StartTime\" < \"EndTime\"");

                            t.HasCheckConstraint("CK_AgendamentoContextual_Preco", "\"Price\" >= 0");

                            t.HasCheckConstraint("CK_AgendamentoContextual_Serie", "(\"SeriesId\" IS NULL AND \"SeriesIndex\" IS NULL) OR (\"SeriesId\" IS NOT NULL AND \"SeriesIndex\" IS NOT NULL AND \"SeriesIndex\" > 0)");

                            t.HasCheckConstraint("CK_AgendamentoContextual_Status", "\"Status\" IN ('Agendado', 'Concluido', 'Cancelado', 'NaoCompareceu')");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.ContextBookingSettings", b =>
                {
                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.Property<int>("CancellationNoticeHours")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("integer")
                        .HasDefaultValue(12);

                    b.HasKey("UserId");

                    b.ToTable("ConfiguracoesAgendaParticular", null, t =>
                        {
                            t.HasCheckConstraint("CK_ConfigAgendaParticular_Prazo", "\"CancellationNoticeHours\" BETWEEN 0 AND 168");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.ContextCustomer", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<bool>("Active")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(true);

                    b.Property<Guid?>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<string>("Email")
                        .IsRequired()
                        .HasMaxLength(256)
                        .HasColumnType("character varying(256)");

                    b.Property<string>("Mobile")
                        .IsRequired()
                        .HasMaxLength(30)
                        .HasColumnType("character varying(30)");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(150)
                        .HasColumnType("character varying(150)");

                    b.Property<Guid?>("PersonalOwnerId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("RegisteredById")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("RegisteredById");

                    b.HasIndex("CompanyId", "Name");

                    b.HasIndex("PersonalOwnerId", "Name");

                    b.ToTable("ClientesContextuais", null, t =>
                        {
                            t.HasCheckConstraint("CK_ClienteContextual_Celular", "length(btrim(\"Mobile\")) > 0");

                            t.HasCheckConstraint("CK_ClienteContextual_Dono", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");

                            t.HasCheckConstraint("CK_ClienteContextual_Email", "length(btrim(\"Email\")) > 0");

                            t.HasCheckConstraint("CK_ClienteContextual_Nome", "length(btrim(\"Name\")) > 0");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.ContextService", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<bool>("Active")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(true);

                    b.Property<Guid?>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<int>("DurationMinutes")
                        .HasColumnType("integer");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(150)
                        .HasColumnType("character varying(150)");

                    b.Property<Guid?>("PersonalOwnerId")
                        .HasColumnType("uuid");

                    b.Property<decimal>("Price")
                        .HasPrecision(12, 2)
                        .HasColumnType("numeric(12,2)");

                    b.Property<Guid?>("ProfessionalOwnerId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("ProfessionalOwnerId");

                    b.HasIndex("PersonalOwnerId", "Name");

                    b.HasIndex("CompanyId", "ProfessionalOwnerId", "Name");

                    b.ToTable("ServicosContextuais", null, t =>
                        {
                            t.HasCheckConstraint("CK_ServicoContextual_Dono", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");

                            t.HasCheckConstraint("CK_ServicoContextual_Duracao", "\"DurationMinutes\" BETWEEN 1 AND 1439");

                            t.HasCheckConstraint("CK_ServicoContextual_Nome", "length(btrim(\"Name\")) > 0");

                            t.HasCheckConstraint("CK_ServicoContextual_Preco", "\"Price\" >= 0");

                            t.HasCheckConstraint("CK_ServicoContextual_Profissional", "\"ProfessionalOwnerId\" IS NULL OR \"CompanyId\" IS NOT NULL");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.CustomerDuplicateReview", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid?>("ActiveSourceCustomerId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("CreatedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTime?>("DecidedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid?>("DecidedById")
                        .HasColumnType("uuid");

                    b.Property<bool>("EmailMatches")
                        .HasColumnType("boolean");

                    b.Property<Guid?>("EmailSourceCustomerId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("FirstCustomerId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("InitialDetectedById")
                        .HasColumnType("uuid");

                    b.Property<bool>("MobileMatches")
                        .HasColumnType("boolean");

                    b.Property<Guid?>("MobileSourceCustomerId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("NameSourceCustomerId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("PersonalOwnerId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("SecondCustomerId")
                        .HasColumnType("uuid");

                    b.Property<string>("Status")
                        .IsConcurrencyToken()
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<Guid?>("SurvivorCustomerId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("DecidedById");

                    b.HasIndex("FirstCustomerId");

                    b.HasIndex("InitialDetectedById");

                    b.HasIndex("SecondCustomerId");

                    b.HasIndex("CompanyId", "FirstCustomerId", "SecondCustomerId")
                        .IsUnique()
                        .HasFilter("\"CompanyId\" IS NOT NULL");

                    b.HasIndex("PersonalOwnerId", "FirstCustomerId", "SecondCustomerId")
                        .IsUnique()
                        .HasFilter("\"PersonalOwnerId\" IS NOT NULL");

                    b.HasIndex("CompanyId", "Status", "CreatedAtUtc", "Id");

                    b.HasIndex("PersonalOwnerId", "Status", "CreatedAtUtc", "Id");

                    b.ToTable("RevisoesClientesSemelhantes", null, t =>
                        {
                            t.HasCheckConstraint("CK_RevisaoClientes_Coincidencia", "\"EmailMatches\" OR \"MobileMatches\"");

                            t.HasCheckConstraint("CK_RevisaoClientes_Decisao", "(\"Status\" = 'Pending' AND \"DecidedAtUtc\" IS NULL AND \"DecidedById\" IS NULL AND \"SurvivorCustomerId\" IS NULL AND \"NameSourceCustomerId\" IS NULL AND \"EmailSourceCustomerId\" IS NULL AND \"MobileSourceCustomerId\" IS NULL AND \"ActiveSourceCustomerId\" IS NULL) OR (\"Status\" = 'Different' AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND \"DecidedAtUtc\" >= \"CreatedAtUtc\" AND \"SurvivorCustomerId\" IS NULL AND \"NameSourceCustomerId\" IS NULL AND \"EmailSourceCustomerId\" IS NULL AND \"MobileSourceCustomerId\" IS NULL AND \"ActiveSourceCustomerId\" IS NULL) OR (\"Status\" = 'Merged' AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND \"DecidedAtUtc\" >= \"CreatedAtUtc\" AND \"SurvivorCustomerId\" IS NOT NULL AND \"NameSourceCustomerId\" IS NOT NULL AND \"EmailSourceCustomerId\" IS NOT NULL AND \"MobileSourceCustomerId\" IS NOT NULL AND \"ActiveSourceCustomerId\" IS NOT NULL)");

                            t.HasCheckConstraint("CK_RevisaoClientes_Dono", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");

                            t.HasCheckConstraint("CK_RevisaoClientes_Par", "\"FirstCustomerId\" < \"SecondCustomerId\"");

                            t.HasCheckConstraint("CK_RevisaoClientes_UnificacaoEscolhas", "(\"Status\" <> 'Merged' AND \"SurvivorCustomerId\" IS NULL AND \"NameSourceCustomerId\" IS NULL AND \"EmailSourceCustomerId\" IS NULL AND \"MobileSourceCustomerId\" IS NULL AND \"ActiveSourceCustomerId\" IS NULL) OR (\"Status\" = 'Merged' AND \"SurvivorCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\") AND \"NameSourceCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\") AND \"EmailSourceCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\") AND \"MobileSourceCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\") AND \"ActiveSourceCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\"))");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.CustomerIdentityMergeMember", b =>
                {
                    b.Property<Guid>("CustomerId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("ReviewId")
                        .HasColumnType("uuid");

                    b.Property<string>("Role")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.HasKey("CustomerId");

                    b.HasIndex("ReviewId", "Role")
                        .IsUnique();

                    b.ToTable("CustomerIdentityMergeMember", null, t =>
                        {
                            t.HasCheckConstraint("CK_CustomerIdentityMergeMember_Role", "\"Role\" IN ('Source', 'Survivor')");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.BookingFinancialSnapshot", b =>
                {
                    b.Property<Guid>("BookingId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("AgreementInvitationId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("CapturedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("CapturedById")
                        .HasColumnType("uuid");

                    b.Property<string>("CommissionBasis")
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<decimal?>("CommissionPercent")
                        .HasColumnType("numeric");

                    b.Property<Guid?>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<string>("Currency")
                        .HasMaxLength(3)
                        .HasColumnType("character varying(3)");

                    b.Property<DateOnly?>("FinancialTermsEffectiveFrom")
                        .HasColumnType("date");

                    b.Property<Guid?>("FinancialTermsVersionId")
                        .HasColumnType("uuid");

                    b.Property<int?>("FinancialTermsVersionNumber")
                        .HasColumnType("integer");

                    b.Property<Guid?>("MembershipId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("OriginalProfessionalId")
                        .HasColumnType("uuid");

                    b.Property<DateOnly>("OriginalServiceDate")
                        .HasColumnType("date");

                    b.Property<Guid?>("PersonalOwnerId")
                        .HasColumnType("uuid");

                    b.Property<long>("PriceCents")
                        .HasColumnType("bigint");

                    b.Property<long?>("RentCents")
                        .HasColumnType("bigint");

                    b.Property<string>("RentPeriod")
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<bool?>("RequiresAbsenceApproval")
                        .HasColumnType("boolean");

                    b.Property<string>("SettlementPeriod")
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.HasKey("BookingId");

                    b.HasIndex("AgreementInvitationId");

                    b.HasIndex("CapturedById");

                    b.HasIndex("CompanyId");

                    b.HasIndex("FinancialTermsVersionId");

                    b.HasIndex("MembershipId");

                    b.HasIndex("OriginalProfessionalId");

                    b.HasIndex("PersonalOwnerId");

                    b.ToTable("BookingFinancialSnapshots", null, t =>
                        {
                            t.HasCheckConstraint("CK_BookingFinancialSnapshot_Context", "(\"State\" = 'Personal' AND \"PersonalOwnerId\" IS NOT NULL AND \"CompanyId\" IS NULL AND \"OriginalProfessionalId\" = \"PersonalOwnerId\" AND \"MembershipId\" IS NULL AND \"AgreementInvitationId\" IS NULL AND \"FinancialTermsVersionId\" IS NULL) OR (\"State\" IN ('Known', 'Unknown') AND \"CompanyId\" IS NOT NULL AND \"PersonalOwnerId\" IS NULL AND \"MembershipId\" IS NOT NULL)");

                            t.HasCheckConstraint("CK_BookingFinancialSnapshot_Money", "(\"Currency\" IS NULL AND \"RentCents\" IS NULL AND \"RentPeriod\" IS NULL AND \"CommissionPercent\" IS NULL AND \"CommissionBasis\" IS NULL AND \"SettlementPeriod\" IS NULL) OR (\"Currency\" IS NOT NULL AND \"Currency\" = 'BRL' AND \"SettlementPeriod\" IS NOT NULL AND \"SettlementPeriod\" IN ('Weekly', 'Fortnightly', 'Monthly') AND (\"RentCents\" IS NOT NULL OR \"CommissionPercent\" IS NOT NULL) AND ((\"RentCents\" IS NULL AND \"RentPeriod\" IS NULL) OR (\"RentCents\" IS NOT NULL AND \"RentPeriod\" IS NOT NULL AND \"RentCents\" BETWEEN 0 AND 999999999999 AND \"RentPeriod\" IN ('Weekly', 'Fortnightly', 'Monthly'))) AND ((\"CommissionPercent\" IS NULL AND \"CommissionBasis\" IS NULL) OR (\"CommissionPercent\" IS NOT NULL AND \"CommissionBasis\" IS NOT NULL AND \"CommissionPercent\" BETWEEN 0 AND 100 AND \"CommissionPercent\" = round(\"CommissionPercent\", 4) AND \"CommissionBasis\" IN ('Concluded', 'Received'))))");

                            t.HasCheckConstraint("CK_BookingFinancialSnapshot_Price", "\"PriceCents\" BETWEEN 0 AND 999999999999");

                            t.HasCheckConstraint("CK_BookingFinancialSnapshot_State", "(\"State\" = 'Known' AND \"FinancialTermsVersionId\" IS NOT NULL AND \"Currency\" IS NOT NULL) OR (\"State\" IN ('Unknown', 'Personal') AND \"Currency\" IS NULL)");

                            t.HasCheckConstraint("CK_BookingFinancialSnapshot_Version", "(\"FinancialTermsVersionId\" IS NULL AND \"FinancialTermsVersionNumber\" IS NULL AND \"FinancialTermsEffectiveFrom\" IS NULL AND \"RequiresAbsenceApproval\" IS NULL) OR (\"FinancialTermsVersionId\" IS NOT NULL AND \"FinancialTermsVersionNumber\" IS NOT NULL AND \"FinancialTermsVersionNumber\" > 0 AND \"FinancialTermsEffectiveFrom\" IS NOT NULL AND \"FinancialTermsEffectiveFrom\" <= \"OriginalServiceDate\" AND \"RequiresAbsenceApproval\" IS NOT NULL AND \"AgreementInvitationId\" IS NOT NULL)");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.CompanyPaidCycleAnnulment", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid>("ActorId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("AnnulledAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("CommandId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("CycleId")
                        .HasColumnType("uuid");

                    b.Property<string>("PayloadHash")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<string>("Reason")
                        .IsRequired()
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)");

                    b.HasKey("Id");

                    b.HasIndex("CompanyId");

                    b.HasIndex("CycleId")
                        .IsUnique();

                    b.HasIndex("ActorId", "CommandId")
                        .IsUnique();

                    b.ToTable("CompanyPaidCycleAnnulments", null, t =>
                        {
                            t.HasCheckConstraint("CK_PaidCycleAnnulment_Hash", "\"PayloadHash\" ~ '^[0-9a-f]{64}$'");

                            t.HasCheckConstraint("CK_PaidCycleAnnulment_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"CycleId\" <> '00000000-0000-0000-0000-000000000000' AND \"CompanyId\" <> '00000000-0000-0000-0000-000000000000' AND \"ActorId\" <> '00000000-0000-0000-0000-000000000000' AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'");

                            t.HasCheckConstraint("CK_PaidCycleAnnulment_Reason", "\"Reason\" = btrim(\"Reason\") AND length(\"Reason\") BETWEEN 10 AND 500 AND \"Reason\" !~ '[[:cntrl:]]'");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.CompanyPaidCycleCommand", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid>("ActorId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("CommandId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("CycleId")
                        .HasColumnType("uuid");

                    b.Property<string>("PayloadHash")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<DateTime>("RecordedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.HasKey("Id");

                    b.HasIndex("CompanyId");

                    b.HasIndex("CycleId")
                        .IsUnique();

                    b.HasIndex("ActorId", "CommandId")
                        .IsUnique();

                    b.ToTable("CompanyPaidCycleCommands", null, t =>
                        {
                            t.HasCheckConstraint("CK_PaidCycleCommand_Hash", "\"PayloadHash\" ~ '^[0-9a-f]{64}$'");

                            t.HasCheckConstraint("CK_PaidCycleCommand_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000' AND \"ActorId\" <> '00000000-0000-0000-0000-000000000000' AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000' AND \"CompanyId\" <> '00000000-0000-0000-0000-000000000000' AND \"CycleId\" <> '00000000-0000-0000-0000-000000000000'");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.FinancialTermsNotice", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<DateTime>("CreatedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<DateTime?>("ReadAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("RecipientId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("VersionId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("RecipientId", "CreatedAtUtc");

                    b.HasIndex("VersionId", "RecipientId", "Kind")
                        .IsUnique();

                    b.ToTable("FinancialTermsNotices", null, t =>
                        {
                            t.HasCheckConstraint("CK_FinancialTermsNotice_Kind", "\"Kind\" IN ('Proposed', 'Accepted', 'Declined', 'Revoked')");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.FinancialTermsVersion", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid>("AgreementInvitationId")
                        .HasColumnType("uuid");

                    b.Property<string>("CommissionBasis")
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<decimal?>("CommissionPercent")
                        .HasColumnType("numeric");

                    b.Property<string>("Currency")
                        .HasMaxLength(3)
                        .HasColumnType("character varying(3)");

                    b.Property<DateTime?>("DecidedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid?>("DecidedById")
                        .HasColumnType("uuid");

                    b.Property<DateOnly>("EffectiveFrom")
                        .HasColumnType("date");

                    b.Property<Guid>("MembershipId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("ProposedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("ProposedById")
                        .HasColumnType("uuid");

                    b.Property<long?>("RentCents")
                        .HasColumnType("bigint");

                    b.Property<string>("RentPeriod")
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<bool>("RequiresAbsenceApproval")
                        .HasColumnType("boolean");

                    b.Property<string>("SettlementPeriod")
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<string>("Status")
                        .IsConcurrencyToken()
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<int>("VersionNumber")
                        .HasColumnType("integer");

                    b.HasKey("Id");

                    b.HasIndex("AgreementInvitationId");

                    b.HasIndex("DecidedById");

                    b.HasIndex("ProposedById");

                    b.HasIndex("MembershipId", "AgreementInvitationId")
                        .IsUnique()
                        .HasFilter("\"Status\" = 'Pending'");

                    b.HasIndex("MembershipId", "VersionNumber")
                        .IsUnique();

                    b.HasIndex("MembershipId", "AgreementInvitationId", "EffectiveFrom")
                        .IsUnique()
                        .HasFilter("\"Status\" = 'Accepted'");

                    b.ToTable("FinancialTermsVersions", null, t =>
                        {
                            t.HasCheckConstraint("CK_FinancialTermsVersion_Decision", "(\"Status\" = 'Pending' AND \"DecidedById\" IS NULL AND \"DecidedAtUtc\" IS NULL) OR (\"Status\" IN ('Accepted', 'Declined', 'Revoked') AND \"DecidedById\" IS NOT NULL AND \"DecidedAtUtc\" IS NOT NULL)");

                            t.HasCheckConstraint("CK_FinancialTermsVersion_Monetary", "(\"Currency\" IS NULL AND \"RentCents\" IS NULL AND \"RentPeriod\" IS NULL AND \"CommissionPercent\" IS NULL AND \"CommissionBasis\" IS NULL AND \"SettlementPeriod\" IS NULL) OR (\"Currency\" IS NOT NULL AND \"Currency\" = 'BRL' AND \"SettlementPeriod\" IS NOT NULL AND \"SettlementPeriod\" IN ('Weekly', 'Fortnightly', 'Monthly') AND (\"RentCents\" IS NOT NULL OR \"CommissionPercent\" IS NOT NULL) AND ((\"RentCents\" IS NULL AND \"RentPeriod\" IS NULL) OR (\"RentCents\" IS NOT NULL AND \"RentPeriod\" IS NOT NULL AND \"RentCents\" BETWEEN 0 AND 999999999999 AND \"RentPeriod\" IN ('Weekly', 'Fortnightly', 'Monthly'))) AND ((\"CommissionPercent\" IS NULL AND \"CommissionBasis\" IS NULL) OR (\"CommissionPercent\" IS NOT NULL AND \"CommissionBasis\" IS NOT NULL AND \"CommissionPercent\" BETWEEN 0 AND 100 AND \"CommissionPercent\" = round(\"CommissionPercent\", 4) AND \"CommissionBasis\" IN ('Concluded', 'Received'))))");

                            t.HasCheckConstraint("CK_FinancialTermsVersion_Number", "\"VersionNumber\" > 0");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.ManualBookingReceipt", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid>("ActorId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("BookingId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("CommandId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("ConfirmedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Currency")
                        .IsRequired()
                        .HasMaxLength(3)
                        .HasColumnType("character varying(3)");

                    b.Property<Guid>("CustomerId")
                        .HasColumnType("uuid");

                    b.Property<string>("CustomerName")
                        .IsRequired()
                        .HasMaxLength(150)
                        .HasColumnType("character varying(150)");

                    b.Property<Guid?>("FinancialOwnerUserId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("FinancialTermsVersionId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("OriginalProfessionalId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("PersonalOwnerId")
                        .HasColumnType("uuid");

                    b.Property<long>("PriceCents")
                        .HasColumnType("bigint");

                    b.Property<string>("ReceiverKind")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<string>("ReceiverName")
                        .IsRequired()
                        .HasMaxLength(150)
                        .HasColumnType("character varying(150)");

                    b.Property<Guid>("ReceiverUserId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("ServiceId")
                        .HasColumnType("uuid");

                    b.Property<string>("ServiceName")
                        .IsRequired()
                        .HasMaxLength(150)
                        .HasColumnType("character varying(150)");

                    b.Property<string>("SnapshotState")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.HasKey("Id");

                    b.HasIndex("BookingId")
                        .IsUnique();

                    b.HasIndex("CustomerId");

                    b.HasIndex("FinancialTermsVersionId");

                    b.HasIndex("OriginalProfessionalId");

                    b.HasIndex("PersonalOwnerId");

                    b.HasIndex("ReceiverUserId");

                    b.HasIndex("ServiceId");

                    b.HasIndex("ActorId", "CommandId")
                        .IsUnique();

                    b.HasIndex("CompanyId", "ConfirmedAtUtc");

                    b.HasIndex("FinancialOwnerUserId", "ConfirmedAtUtc");

                    b.ToTable("ManualBookingReceipts", null, t =>
                        {
                            t.HasCheckConstraint("CK_ManualReceipt_Context", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");

                            t.HasCheckConstraint("CK_ManualReceipt_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'::uuid");

                            t.HasCheckConstraint("CK_ManualReceipt_KnownVersion", "\"SnapshotState\" <> 'Known' OR \"FinancialTermsVersionId\" IS NOT NULL");

                            t.HasCheckConstraint("CK_ManualReceipt_Mode", "(\"ReceiverKind\" = 'Personal' AND \"CompanyId\" IS NULL AND \"PersonalOwnerId\" = \"ActorId\" AND \"OriginalProfessionalId\" = \"ActorId\" AND \"FinancialOwnerUserId\" = \"ActorId\" AND \"FinancialOwnerUserId\" IS NOT NULL AND \"SnapshotState\" = 'Personal' AND \"FinancialTermsVersionId\" IS NULL) OR (\"ReceiverKind\" = 'ProfessionalDirect' AND \"CompanyId\" IS NOT NULL AND \"PersonalOwnerId\" IS NULL AND \"OriginalProfessionalId\" = \"ActorId\" AND \"FinancialOwnerUserId\" = \"ActorId\" AND \"FinancialOwnerUserId\" IS NOT NULL AND \"SnapshotState\" IN ('Known', 'Unknown')) OR (\"ReceiverKind\" = 'CompanyCash' AND \"CompanyId\" IS NOT NULL AND \"PersonalOwnerId\" IS NULL AND \"FinancialOwnerUserId\" IS NULL AND \"SnapshotState\" IN ('Known', 'Unknown'))");

                            t.HasCheckConstraint("CK_ManualReceipt_Names", "length(btrim(\"CustomerName\")) > 0 AND length(btrim(\"ServiceName\")) > 0 AND length(btrim(\"ReceiverName\")) > 0");

                            t.HasCheckConstraint("CK_ManualReceipt_Price", "\"PriceCents\" BETWEEN 1 AND 999999999999 AND \"Currency\" = 'BRL'");

                            t.HasCheckConstraint("CK_ManualReceipt_Receiver", "\"ReceiverUserId\" = \"ActorId\"");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.PersonalExpense", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<long>("AmountCents")
                        .HasColumnType("bigint");

                    b.Property<string>("Category")
                        .IsRequired()
                        .HasMaxLength(60)
                        .HasColumnType("character varying(60)");

                    b.Property<Guid>("CommandId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("CreatedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("CreatedById")
                        .HasColumnType("uuid");

                    b.Property<string>("Currency")
                        .IsRequired()
                        .HasMaxLength(3)
                        .HasColumnType("character varying(3)");

                    b.Property<string>("Description")
                        .IsRequired()
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)");

                    b.Property<DateOnly>("OccurrenceDate")
                        .HasColumnType("date");

                    b.Property<Guid>("PersonalOwnerId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("CreatedById");

                    b.HasIndex("PersonalOwnerId", "CommandId")
                        .IsUnique();

                    b.HasIndex("PersonalOwnerId", "OccurrenceDate", "Id");

                    b.ToTable("PersonalExpenses", null, t =>
                        {
                            t.HasCheckConstraint("CK_PersonalExpense_Amount", "\"AmountCents\" BETWEEN 1 AND 999999999999 AND \"Currency\" = 'BRL'");

                            t.HasCheckConstraint("CK_PersonalExpense_Author", "\"CreatedById\" = \"PersonalOwnerId\"");

                            t.HasCheckConstraint("CK_PersonalExpense_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"PersonalOwnerId\" <> '00000000-0000-0000-0000-000000000000'::uuid");

                            t.HasCheckConstraint("CK_PersonalExpense_OccurrenceDate", "\"OccurrenceDate\" BETWEEN DATE '2000-01-01' AND DATE '2099-12-31'");

                            t.HasCheckConstraint("CK_PersonalExpense_Text", "length(btrim(\"Category\")) > 0 AND length(btrim(\"Description\")) > 0");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.PersonalExpensePayment", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid>("CommandId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("ExpenseId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("PaidAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("PaidById")
                        .HasColumnType("uuid");

                    b.Property<Guid>("PersonalOwnerId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("ExpenseId")
                        .IsUnique();

                    b.HasIndex("PaidById");

                    b.HasIndex("ExpenseId", "PersonalOwnerId");

                    b.HasIndex("PersonalOwnerId", "CommandId")
                        .IsUnique();

                    b.ToTable("PersonalExpensePayments", null, t =>
                        {
                            t.HasCheckConstraint("CK_PersonalExpensePayment_Author", "\"PaidById\" = \"PersonalOwnerId\"");

                            t.HasCheckConstraint("CK_PersonalExpensePayment_Identity", "\"Id\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"CommandId\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"ExpenseId\" <> '00000000-0000-0000-0000-000000000000'::uuid AND \"PersonalOwnerId\" <> '00000000-0000-0000-0000-000000000000'::uuid");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.SubscriptionPaidCycle", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<Guid?>("AnnulmentId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("CompanyId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("EndsAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("EvidenceReference")
                        .IsRequired()
                        .HasMaxLength(150)
                        .HasColumnType("character varying(150)");

                    b.Property<string>("Origin")
                        .IsRequired()
                        .HasMaxLength(30)
                        .HasColumnType("character varying(30)");

                    b.Property<Guid?>("PersonalOwnerId")
                        .HasColumnType("uuid");

                    b.Property<DateTime>("RecordedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<int?>("SpaceLimit")
                        .HasColumnType("integer");

                    b.Property<DateTime>("StartsAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.HasKey("Id");

                    b.HasIndex("CompanyId", "StartsAtUtc");

                    b.HasIndex("Origin", "EvidenceReference")
                        .IsUnique()
                        .HasFilter("\"AnnulmentId\" IS NULL");

                    b.HasIndex("PersonalOwnerId", "StartsAtUtc");

                    b.ToTable("SubscriptionPaidCycles", null, t =>
                        {
                            t.HasCheckConstraint("CK_PaidCycle_Capacity", "(\"PersonalOwnerId\" IS NOT NULL AND \"SpaceLimit\" IS NULL) OR (\"CompanyId\" IS NOT NULL AND \"SpaceLimit\" IN (5,10,20) AND \"SpaceLimit\" IS NOT NULL)");

                            t.HasCheckConstraint("CK_PaidCycle_Context", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");

                            t.HasCheckConstraint("CK_PaidCycle_Evidence", "length(btrim(\"EvidenceReference\")) > 0");

                            t.HasCheckConstraint("CK_PaidCycle_Origin", "\"Origin\" IN ('ApprovedPayment','SyntheticTest')");

                            t.HasCheckConstraint("CK_PaidCycle_Period", "\"StartsAtUtc\" < \"EndsAtUtc\"");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Models.Usuario", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<bool>("AccessEnabled")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("boolean")
                        .HasDefaultValue(true);

                    b.Property<int>("AccessFailedCount")
                        .HasColumnType("integer");

                    b.Property<bool>("CanManageUsers")
                        .HasColumnType("boolean");

                    b.Property<string>("ConcurrencyStamp")
                        .IsConcurrencyToken()
                        .HasColumnType("text");

                    b.Property<string>("Email")
                        .HasMaxLength(256)
                        .HasColumnType("character varying(256)");

                    b.Property<bool>("EmailConfirmed")
                        .HasColumnType("boolean");

                    b.Property<bool>("LockoutEnabled")
                        .HasColumnType("boolean");

                    b.Property<DateTimeOffset?>("LockoutEnd")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Nome")
                        .IsRequired()
                        .HasMaxLength(150)
                        .HasColumnType("character varying(150)");

                    b.Property<string>("NormalizedEmail")
                        .HasMaxLength(256)
                        .HasColumnType("character varying(256)");

                    b.Property<string>("NormalizedUserName")
                        .HasMaxLength(256)
                        .HasColumnType("character varying(256)");

                    b.Property<string>("PasswordHash")
                        .HasColumnType("text");

                    b.Property<bool>("PendingInvitation")
                        .HasColumnType("boolean");

                    b.Property<bool>("PendingSignup")
                        .HasColumnType("boolean");

                    b.Property<string>("PhoneNumber")
                        .HasColumnType("text");

                    b.Property<bool>("PhoneNumberConfirmed")
                        .HasColumnType("boolean");

                    b.Property<DateTime?>("PrivacyAcceptedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("PrivacyNoticeVersion")
                        .HasMaxLength(80)
                        .HasColumnType("character varying(80)");

                    b.Property<string>("SecurityStamp")
                        .HasColumnType("text");

                    b.Property<DateTime?>("SignupCreatedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTime?>("SignupRequestedAtUtc")
                        .HasColumnType("timestamp with time zone");

                    b.Property<bool>("TwoFactorEnabled")
                        .HasColumnType("boolean");

                    b.Property<string>("UserName")
                        .HasMaxLength(256)
                        .HasColumnType("character varying(256)");

                    b.HasKey("Id");

                    b.HasIndex("NormalizedEmail")
                        .IsUnique()
                        .HasDatabaseName("EmailIndex");

                    b.HasIndex("NormalizedUserName")
                        .IsUnique()
                        .HasDatabaseName("UserNameIndex");

                    b.HasIndex("SignupCreatedAtUtc");

                    b.HasIndex("PendingSignup", "SignupRequestedAtUtc");

                    b.ToTable("AspNetUsers", null, t =>
                        {
                            t.HasCheckConstraint("CK_Account_PrivacyConsent", "(\"PrivacyNoticeVersion\" IS NULL) = (\"PrivacyAcceptedAtUtc\" IS NULL)");

                            t.HasCheckConstraint("CK_Account_SignupInvitation", "NOT (\"PendingInvitation\" AND \"PendingSignup\")");

                            t.HasCheckConstraint("CK_Account_SignupState", "(\"PendingSignup\" AND \"SignupRequestedAtUtc\" IS NOT NULL AND \"SignupCreatedAtUtc\" IS NOT NULL AND \"PasswordHash\" IS NULL AND NOT \"EmailConfirmed\" AND NOT \"CanManageUsers\") OR (NOT \"PendingSignup\" AND \"SignupRequestedAtUtc\" IS NULL)");

                            t.HasCheckConstraint("CK_Usuario_Nome", "length(btrim(\"Nome\")) > 0");
                        });
                });

            modelBuilder.Entity("Agendamentos.Api.Operations.OperationState", b =>
                {
                    b.Property<string>("Tipo")
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)");

                    b.Property<long?>("Bytes")
                        .HasColumnType("bigint");

                    b.Property<string>("Detalhe")
                        .IsRequired()
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)");

                    b.Property<bool>("Sucesso")
                        .HasColumnType("boolean");

                    b.Property<int?>("Tabelas")
                        .HasColumnType("integer");

                    b.Property<DateTime>("UltimaTentativa")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTime?>("UltimoSucesso")
                        .HasColumnType("timestamp with time zone");

                    b.HasKey("Tipo");

                    b.ToTable("OperationStates");
                });

            modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityRole<System.Guid>", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid");

                    b.Property<string>("ConcurrencyStamp")
                        .IsConcurrencyToken()
                        .HasColumnType("text");

                    b.Property<string>("Name")
                        .HasMaxLength(256)
                        .HasColumnType("character varying(256)");

                    b.Property<string>("NormalizedName")
                        .HasMaxLength(256)
                        .HasColumnType("character varying(256)");

                    b.HasKey("Id");

                    b.HasIndex("NormalizedName")
                        .IsUnique()
                        .HasDatabaseName("RoleNameIndex");

                    b.ToTable("AspNetRoles", (string)null);
                });

            modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityRoleClaim<System.Guid>", b =>
                {
                    b.Property<int>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("integer");

                    NpgsqlPropertyBuilderExtensions.UseIdentityByDefaultColumn(b.Property<int>("Id"));

                    b.Property<string>("ClaimType")
                        .HasColumnType("text");

                    b.Property<string>("ClaimValue")
                        .HasColumnType("text");

                    b.Property<Guid>("RoleId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("RoleId");

                    b.ToTable("AspNetRoleClaims", (string)null);
                });

            modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserClaim<System.Guid>", b =>
                {
                    b.Property<int>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("integer");

                    NpgsqlPropertyBuilderExtensions.UseIdentityByDefaultColumn(b.Property<int>("Id"));

                    b.Property<string>("ClaimType")
                        .HasColumnType("text");

                    b.Property<string>("ClaimValue")
                        .HasColumnType("text");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("UserId");

                    b.ToTable("AspNetUserClaims", (string)null);
                });

            modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserLogin<System.Guid>", b =>
                {
                    b.Property<string>("LoginProvider")
                        .HasColumnType("text");

                    b.Property<string>("ProviderKey")
                        .HasColumnType("text");

                    b.Property<string>("ProviderDisplayName")
                        .HasColumnType("text");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.HasKey("LoginProvider", "ProviderKey");

                    b.HasIndex("UserId");

                    b.ToTable("AspNetUserLogins", (string)null);
                });

            modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserRole<System.Guid>", b =>
                {
                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("RoleId")
                        .HasColumnType("uuid");

                    b.HasKey("UserId", "RoleId");

                    b.HasIndex("RoleId");

                    b.ToTable("AspNetUserRoles", (string)null);
                });

            modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserToken<System.Guid>", b =>
                {
                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.Property<string>("LoginProvider")
                        .HasColumnType("text");

                    b.Property<string>("Name")
                        .HasColumnType("text");

                    b.Property<string>("Value")
                        .HasColumnType("text");

                    b.HasKey("UserId", "LoginProvider", "Name");

                    b.ToTable("AspNetUserTokens", (string)null);
                });

            modelBuilder.Entity("Agendamentos.Api.Accounts.AccountLink", b =>
                {
                    b.HasOne("Agendamentos.Api.Companies.CompanyInvitation", null)
                        .WithMany()
                        .HasForeignKey("CompanyInvitationId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", "User")
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("User");
                });

            modelBuilder.Entity("Agendamentos.Api.Accounts.AccountMessageAttempt", b =>
                {
                    b.HasOne("Agendamentos.Api.Accounts.AccountLink", null)
                        .WithMany()
                        .HasForeignKey("AccountLinkId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Accounts.AccountMessageJob", null)
                        .WithMany()
                        .HasForeignKey("JobId", "Kind")
                        .HasPrincipalKey("Id", "Kind")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("Agendamentos.Api.Accounts.AccountMessageCapture", b =>
                {
                    b.HasOne("Agendamentos.Api.Accounts.AccountMessageAttempt", null)
                        .WithMany()
                        .HasForeignKey("AttemptId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("Agendamentos.Api.Accounts.AccountMessageJob", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Accounts.AccountMessageAttempt", null)
                        .WithMany()
                        .HasForeignKey("CurrentAttemptId", "Id")
                        .HasPrincipalKey("Id", "JobId")
                        .OnDelete(DeleteBehavior.Restrict);
                });

            modelBuilder.Entity("Agendamentos.Api.Accounts.BrowserSession", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", "User")
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("User");
                });

            modelBuilder.Entity("Agendamentos.Api.Communications.LocalInboxEntry", b =>
                {
                    b.HasOne("Agendamentos.Api.Communications.NotificationJob", "Job")
                        .WithOne()
                        .HasForeignKey("Agendamentos.Api.Communications.LocalInboxEntry", "JobId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("Job");
                });

            modelBuilder.Entity("Agendamentos.Api.Communications.NotificationJob", b =>
                {
                    b.HasOne("Agendamentos.Api.Contexts.ContextBooking", "Booking")
                        .WithMany()
                        .HasForeignKey("BookingId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Companies.Empresa", "Company")
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Contexts.ContextCustomer", "Customer")
                        .WithMany()
                        .HasForeignKey("CustomerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", "PersonalOwner")
                        .WithMany()
                        .HasForeignKey("PersonalOwnerId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Contexts.BookingChangeProposal", "Proposal")
                        .WithMany()
                        .HasForeignKey("ProposalId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.Navigation("Booking");

                    b.Navigation("Company");

                    b.Navigation("Customer");

                    b.Navigation("PersonalOwner");

                    b.Navigation("Proposal");
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.CompanyInvitation", b =>
                {
                    b.HasOne("Agendamentos.Api.Companies.Empresa", "Company")
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", "Invitee")
                        .WithMany()
                        .HasForeignKey("InviteeId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.CompanyInvitation", "ReplacedInvitation")
                        .WithMany()
                        .HasForeignKey("ReplacesInvitationId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.Navigation("Company");

                    b.Navigation("Invitee");

                    b.Navigation("ReplacedInvitation");
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.ContractedPeriod", b =>
                {
                    b.HasOne("Agendamentos.Api.Companies.CompanyInvitation", "Invitation")
                        .WithMany("Periods")
                        .HasForeignKey("InvitationId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.EspacoEmpresa", "Space")
                        .WithMany()
                        .HasForeignKey("SpaceId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("Invitation");

                    b.Navigation("Space");
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.Empresa", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", "Proprietario")
                        .WithMany()
                        .HasForeignKey("ProprietarioId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("Proprietario");
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.EspacoEmpresa", b =>
                {
                    b.HasOne("Agendamentos.Api.Companies.Empresa", "Empresa")
                        .WithMany()
                        .HasForeignKey("EmpresaId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("Empresa");
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.MembershipExitRequest", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("DecidedById")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Companies.VinculoEmpresa", "Membership")
                        .WithMany()
                        .HasForeignKey("MembershipId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("Membership");
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.PermissaoVinculo", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("ConcedidaPorId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.VinculoEmpresa", "Vinculo")
                        .WithMany()
                        .HasForeignKey("VinculoId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired();

                    b.Navigation("Vinculo");
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.VinculoEmpresa", b =>
                {
                    b.HasOne("Agendamentos.Api.Companies.CompanyInvitation", null)
                        .WithMany()
                        .HasForeignKey("AcceptedInvitationId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Companies.Empresa", "Empresa")
                        .WithMany()
                        .HasForeignKey("EmpresaId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", "Usuario")
                        .WithMany()
                        .HasForeignKey("UsuarioId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("Empresa");

                    b.Navigation("Usuario");
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.BookingChangeProposal", b =>
                {
                    b.HasOne("Agendamentos.Api.Contexts.ContextBooking", "Booking")
                        .WithMany()
                        .HasForeignKey("BookingId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.Empresa", "Company")
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Contexts.ContextCustomer", "Customer")
                        .WithMany()
                        .HasForeignKey("CustomerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Contexts.ContextCustomer", "IdentityCustomer")
                        .WithMany()
                        .HasForeignKey("IdentityCustomerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", "OriginalProfessional")
                        .WithMany()
                        .HasForeignKey("OriginalProfessionalId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.EspacoEmpresa", "OriginalSpace")
                        .WithMany()
                        .HasForeignKey("OriginalSpaceId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", "PersonalOwner")
                        .WithMany()
                        .HasForeignKey("PersonalOwnerId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", "Professional")
                        .WithMany()
                        .HasForeignKey("ProfessionalId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.EspacoEmpresa", "Space")
                        .WithMany()
                        .HasForeignKey("SpaceId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.Navigation("Booking");

                    b.Navigation("Company");

                    b.Navigation("Customer");

                    b.Navigation("IdentityCustomer");

                    b.Navigation("OriginalProfessional");

                    b.Navigation("OriginalSpace");

                    b.Navigation("PersonalOwner");

                    b.Navigation("Professional");

                    b.Navigation("Space");
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.CompanyBookingExceptionDecision", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("ActorId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Companies.CompanyInvitation", null)
                        .WithMany()
                        .HasForeignKey("ObservedCurrentInvitationId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Contexts.CustomerDuplicateReview", null)
                        .WithMany()
                        .HasForeignKey("ObservedIdentityReviewId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Companies.VinculoEmpresa", null)
                        .WithMany()
                        .HasForeignKey("ObservedMembershipId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("ObservedOwnerId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Companies.CompanyInvitation", null)
                        .WithMany()
                        .HasForeignKey("ObservedRootInvitationId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Contexts.CompanyBookingExceptionProposal", null)
                        .WithMany()
                        .HasForeignKey("ProposalId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Contexts.CompanyBookingExceptionDecision", null)
                        .WithMany()
                        .HasForeignKey("TriggeredByDecisionId")
                        .OnDelete(DeleteBehavior.Restrict);
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.CompanyBookingExceptionProposal", b =>
                {
                    b.HasOne("Agendamentos.Api.Contexts.ContextBooking", null)
                        .WithMany()
                        .HasForeignKey("BookingId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Companies.Empresa", null)
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("CreatedById")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.CompanyInvitation", null)
                        .WithMany()
                        .HasForeignKey("CurrentInvitationId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Contexts.ContextCustomer", null)
                        .WithMany()
                        .HasForeignKey("CustomerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Contexts.ContextCustomer", null)
                        .WithMany()
                        .HasForeignKey("IdentityCustomerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.VinculoEmpresa", null)
                        .WithMany()
                        .HasForeignKey("MembershipId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("OwnerIdAtCreation")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("ProfessionalId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.CompanyInvitation", null)
                        .WithMany()
                        .HasForeignKey("RootInvitationId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Contexts.ContextService", null)
                        .WithMany()
                        .HasForeignKey("ServiceId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.EspacoEmpresa", null)
                        .WithMany()
                        .HasForeignKey("SpaceId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.ContextBooking", b =>
                {
                    b.HasOne("Agendamentos.Api.Companies.Empresa", "Company")
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Contexts.ContextCustomer", "Customer")
                        .WithMany()
                        .HasForeignKey("CustomerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Contexts.ContextCustomer", "IdentityCustomer")
                        .WithMany()
                        .HasForeignKey("IdentityCustomerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", "PersonalOwner")
                        .WithMany()
                        .HasForeignKey("PersonalOwnerId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", "Professional")
                        .WithMany()
                        .HasForeignKey("ProfessionalId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Contexts.ContextService", "Service")
                        .WithMany()
                        .HasForeignKey("ServiceId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.EspacoEmpresa", "Space")
                        .WithMany()
                        .HasForeignKey("SpaceId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.Navigation("Company");

                    b.Navigation("Customer");

                    b.Navigation("IdentityCustomer");

                    b.Navigation("PersonalOwner");

                    b.Navigation("Professional");

                    b.Navigation("Service");

                    b.Navigation("Space");
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.ContextBookingSettings", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", "User")
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("User");
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.ContextCustomer", b =>
                {
                    b.HasOne("Agendamentos.Api.Companies.Empresa", "Company")
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", "PersonalOwner")
                        .WithMany()
                        .HasForeignKey("PersonalOwnerId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", "RegisteredBy")
                        .WithMany()
                        .HasForeignKey("RegisteredById")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("Company");

                    b.Navigation("PersonalOwner");

                    b.Navigation("RegisteredBy");
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.ContextService", b =>
                {
                    b.HasOne("Agendamentos.Api.Companies.Empresa", "Company")
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", "PersonalOwner")
                        .WithMany()
                        .HasForeignKey("PersonalOwnerId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", "ProfessionalOwner")
                        .WithMany()
                        .HasForeignKey("ProfessionalOwnerId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.Navigation("Company");

                    b.Navigation("PersonalOwner");

                    b.Navigation("ProfessionalOwner");
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.CustomerDuplicateReview", b =>
                {
                    b.HasOne("Agendamentos.Api.Companies.Empresa", "Company")
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", "DecidedBy")
                        .WithMany()
                        .HasForeignKey("DecidedById")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Contexts.ContextCustomer", "FirstCustomer")
                        .WithMany()
                        .HasForeignKey("FirstCustomerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", "InitialDetectedBy")
                        .WithMany()
                        .HasForeignKey("InitialDetectedById")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", "PersonalOwner")
                        .WithMany()
                        .HasForeignKey("PersonalOwnerId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Contexts.ContextCustomer", "SecondCustomer")
                        .WithMany()
                        .HasForeignKey("SecondCustomerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("Company");

                    b.Navigation("DecidedBy");

                    b.Navigation("FirstCustomer");

                    b.Navigation("InitialDetectedBy");

                    b.Navigation("PersonalOwner");

                    b.Navigation("SecondCustomer");
                });

            modelBuilder.Entity("Agendamentos.Api.Contexts.CustomerIdentityMergeMember", b =>
                {
                    b.HasOne("Agendamentos.Api.Contexts.ContextCustomer", "Customer")
                        .WithMany()
                        .HasForeignKey("CustomerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Contexts.CustomerDuplicateReview", "Review")
                        .WithMany()
                        .HasForeignKey("ReviewId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("Customer");

                    b.Navigation("Review");
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.BookingFinancialSnapshot", b =>
                {
                    b.HasOne("Agendamentos.Api.Companies.CompanyInvitation", null)
                        .WithMany()
                        .HasForeignKey("AgreementInvitationId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Contexts.ContextBooking", "Booking")
                        .WithOne()
                        .HasForeignKey("Agendamentos.Api.Finance.BookingFinancialSnapshot", "BookingId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("CapturedById")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.Empresa", null)
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Finance.FinancialTermsVersion", null)
                        .WithMany()
                        .HasForeignKey("FinancialTermsVersionId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Companies.VinculoEmpresa", null)
                        .WithMany()
                        .HasForeignKey("MembershipId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("OriginalProfessionalId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("PersonalOwnerId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.Navigation("Booking");
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.CompanyPaidCycleAnnulment", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("ActorId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.Empresa", null)
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Finance.SubscriptionPaidCycle", null)
                        .WithMany()
                        .HasForeignKey("CycleId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.CompanyPaidCycleCommand", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("ActorId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.Empresa", null)
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Finance.SubscriptionPaidCycle", null)
                        .WithMany()
                        .HasForeignKey("CycleId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.FinancialTermsNotice", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("RecipientId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Finance.FinancialTermsVersion", "Version")
                        .WithMany()
                        .HasForeignKey("VersionId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("Version");
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.FinancialTermsVersion", b =>
                {
                    b.HasOne("Agendamentos.Api.Companies.CompanyInvitation", null)
                        .WithMany()
                        .HasForeignKey("AgreementInvitationId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("DecidedById")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Companies.VinculoEmpresa", "Membership")
                        .WithMany()
                        .HasForeignKey("MembershipId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("ProposedById")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.Navigation("Membership");
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.ManualBookingReceipt", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("ActorId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Finance.BookingFinancialSnapshot", null)
                        .WithMany()
                        .HasForeignKey("BookingId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Contexts.ContextBooking", null)
                        .WithMany()
                        .HasForeignKey("BookingId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Companies.Empresa", null)
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Contexts.ContextCustomer", null)
                        .WithMany()
                        .HasForeignKey("CustomerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("FinancialOwnerUserId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Finance.FinancialTermsVersion", null)
                        .WithMany()
                        .HasForeignKey("FinancialTermsVersionId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("OriginalProfessionalId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("PersonalOwnerId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("ReceiverUserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Contexts.ContextService", null)
                        .WithMany()
                        .HasForeignKey("ServiceId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.PersonalExpense", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("CreatedById")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("PersonalOwnerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.PersonalExpensePayment", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("PaidById")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Finance.PersonalExpense", null)
                        .WithMany()
                        .HasForeignKey("ExpenseId", "PersonalOwnerId")
                        .HasPrincipalKey("Id", "PersonalOwnerId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("Agendamentos.Api.Finance.SubscriptionPaidCycle", b =>
                {
                    b.HasOne("Agendamentos.Api.Companies.Empresa", null)
                        .WithMany()
                        .HasForeignKey("CompanyId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("PersonalOwnerId")
                        .OnDelete(DeleteBehavior.Restrict);
                });

            modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityRoleClaim<System.Guid>", b =>
                {
                    b.HasOne("Microsoft.AspNetCore.Identity.IdentityRole<System.Guid>", null)
                        .WithMany()
                        .HasForeignKey("RoleId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired();
                });

            modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserClaim<System.Guid>", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired();
                });

            modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserLogin<System.Guid>", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired();
                });

            modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserRole<System.Guid>", b =>
                {
                    b.HasOne("Microsoft.AspNetCore.Identity.IdentityRole<System.Guid>", null)
                        .WithMany()
                        .HasForeignKey("RoleId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired();

                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired();
                });

            modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserToken<System.Guid>", b =>
                {
                    b.HasOne("Agendamentos.Api.Models.Usuario", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired();
                });

            modelBuilder.Entity("Agendamentos.Api.Companies.CompanyInvitation", b =>
                {
                    b.Navigation("Periods");
                });
#pragma warning restore 612, 618
        }
    }
}
