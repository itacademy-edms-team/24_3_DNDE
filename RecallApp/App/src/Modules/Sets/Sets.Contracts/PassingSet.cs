namespace Sets.Contracts;

/// <summary>
/// Представляет набор в проекции для прохождения.
/// </summary>
/// <param name="Id">Идентификатор набора.</param>
/// <param name="Title">Название набора.</param>
/// <param name="Elements">Живые элементы без заглушек в порядке автора.</param>
public sealed record PassingSet(Guid Id, string Title, IReadOnlyList<PassingElement> Elements);
