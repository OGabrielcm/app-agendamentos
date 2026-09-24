using Xunit;

// Cada classe inicia seu próprio PostgreSQL; serialize as classes sem alterar as corridas internas dos testes.
[assembly: CollectionBehavior(MaxParallelThreads = 1)]
