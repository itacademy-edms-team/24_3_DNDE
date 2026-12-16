using Common.Application.Idempotency;

namespace Sets.Application.Abstractions;

/// <summary>
/// Определяет хранилище идемпотентности модуля Sets.
/// </summary>
/// <remarks>
/// Реализация у каждого модуля своя - со своей схемой БД,
/// а один общий <see cref="IIdempotencyStore"/> в контейнере нельзя зарегистрировать дважды.
/// </remarks>
public interface ISetsIdempotencyStore : IIdempotencyStore;
