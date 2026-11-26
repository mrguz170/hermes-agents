using Xunit;

// Los tests comparten una sola base de datos de Testcontainers y varios truncan tablas:
// la paralelización entre clases causaría interferencia cruzada.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
