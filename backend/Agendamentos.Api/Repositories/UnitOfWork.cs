using System.Data;
using Agendamentos.Api.Data;
using Agendamentos.Api.Interfaces;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Repositories;

public sealed class UnitOfWork(IDbContextFactory<AppDbContext> factory) : IUnitOfWork
{
    public async Task<T> ReadAsync<T>(Func<IRepository, CancellationToken, Task<T>> action, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await action(new CatalogRepository(db), ct);
    }
    public async Task<T> WriteAsync<T>(Func<IRepository, CancellationToken, Task<T>> action, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            // Uma tentativa recebe um contexto novo, inclusive após falha durante o commit.
            await using var db = await factory.CreateDbContextAsync(ct);
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            try
            {
                var result = await action(new CatalogRepository(db), ct);
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return result;
            }
            catch (Exception error) when (Retryable(error))
            {
                // Um COMMIT rejeitado pode já ter encerrado a transação no provider.
                // Dispose desfaz somente o que ainda estiver aberto e libera antes do backoff.
                await transaction.DisposeAsync();
                if (attempt == 2) throw new BusinessException(409, "CONCORRENCIA_REPETIR", "A operação encontrou concorrência. Atualize os dados e tente novamente.");
                await Task.Delay(TimeSpan.FromMilliseconds(25 * (attempt + 1)), ct);
            }
            catch (Exception error) when (Postgres(error) is
            {
                SqlState: PostgresErrorCodes.ExclusionViolation,
                ConstraintName: "excl_overlap_por_prestador" or "excl_overlap_global"
            })
            {
                throw new BusinessException(409, "HORARIO_INDISPONIVEL", "Horário indisponível para esta agenda.");
            }
            catch (Exception error) when (Postgres(error)?.SqlState is PostgresErrorCodes.RestrictViolation or PostgresErrorCodes.ForeignKeyViolation)
            {
                throw BusinessException.Linked();
            }
            catch (Exception error) when (Postgres(error)?.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                throw new BusinessException(409, "CONCORRENCIA_REPETIR", "Já existe um registro correspondente. Atualize os dados.");
            }
        }
    }
    private static PostgresException? Postgres(Exception error)
    {
        // O provider pode envolver DbUpdateException em InvalidOperationException.
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is PostgresException postgres) return postgres;
        return null;
    }
    private static bool Retryable(Exception error) => Postgres(error)?.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected;
}
