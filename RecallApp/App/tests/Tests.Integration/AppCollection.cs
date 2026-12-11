namespace Tests.Integration;

/// <summary>
/// Коллекция для запуска тестов на одном общем хосте.
/// </summary>
[CollectionDefinition("App")]
public sealed class AppCollection : ICollectionFixture<AppFactory>
{
}
