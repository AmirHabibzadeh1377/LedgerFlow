namespace LedgerFlow.Contracts;

public record Message(Guid EventId, string Type, int Version, Guid AggregateId, DateTime OccurredAt, string CorrelationId, object Payload);
