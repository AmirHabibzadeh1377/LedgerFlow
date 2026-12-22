using Xunit;
// Serialize fixture creation. Each contention scenario still uses parallel SQL connections.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
