using System;

namespace Ankilingo.Models;

/// <summary>Runs several store writes as one atomic unit.</summary>
public interface IUnitOfWork
{
    /// <summary>
    ///     Runs <paramref name="work" /> so that its store writes are committed together or not at
    ///     all. Nested calls join the outer unit.
    /// </summary>
    void Run(Action work);

    /// <inheritdoc cref="Run(Action)" />
    T Run<T>(Func<T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        T result = default!;
        Run(() => { result = work(); });
        return result;
    }
}
