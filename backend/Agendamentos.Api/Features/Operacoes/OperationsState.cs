using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Operations;

public sealed class OperationState
{
    public required string Tipo { get; set; }
    public bool Sucesso { get; set; }
    public DateTime UltimaTentativa { get; set; }
    public DateTime? UltimoSucesso { get; set; }
    public required string Detalhe { get; set; }
    public long? Bytes { get; set; }
    public int? Tabelas { get; set; }
}
public sealed class OperationStateConfiguration : IEntityTypeConfiguration<OperationState>
{
    public void Configure(EntityTypeBuilder<OperationState> entity)
    {
        entity.HasKey(x => x.Tipo);
        entity.Property(x => x.Tipo).HasMaxLength(20);
        entity.Property(x => x.Detalhe).HasMaxLength(500);
    }
}
public sealed record OperationReport([Required] string Tipo, bool Sucesso, [Required, StringLength(500)] string Detalhe, long? Bytes, int? Tabelas, DateTimeOffset? ReferenciaEm = null);
public sealed class ApiCounters
{
    private long _requests;
    private long _failures;
    public DateTime Since { get; } = DateTime.UtcNow;
    public long Requests => Interlocked.Read(ref _requests);
    public long Failures => Interlocked.Read(ref _failures);
    public void Request() => Interlocked.Increment(ref _requests);
    public void Failure() => Interlocked.Increment(ref _failures);
}
