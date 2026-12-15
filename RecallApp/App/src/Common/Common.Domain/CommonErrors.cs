using ErrorOr;

namespace Common.Domain;

/// <summary>
/// Определяет общесистемные ошибки домена.
/// </summary>
/// <remarks>
/// Сюда попадают только ошибки, не привязанные к конкретному модулю;
/// ошибки бизнес-правил живут в своём модуле.
/// </remarks>
public static class CommonErrors
{
    /// <summary>
    /// Определяет ошибки служебных отметок времени.
    /// </summary>
    /// <remarks>
    /// Проверяются только при чтении из БД: код попадает в текст исключения
    /// <see cref="InvalidOperationException"/> из конструктора <see cref="AuditMetadata"/> и дальше - в лог.
    /// Аудит является служебным VO: его создаёт вызывающий код, а не пользовательский ввод,
    /// поэтому фабрика не возвращает ErrorOr - клиент не создаёт аудит своим вводом напрямую.
    /// В ответ API и ProblemDetails эти ошибки не попадают.
    /// </remarks>
    public static class Audit
    {
        /// <summary>Момент изменения раньше момента создания.</summary>
        public static readonly Error UpdatedBeforeCreated = Error.Unexpected(
            code: "Audit.UpdatedAtBeforeCreatedAt",
            description: "UpdatedAt is earlier than CreatedAt.");

        /// <summary>Момент удаления раньше момента создания.</summary>
        public static readonly Error DeletedBeforeCreated = Error.Unexpected(
            code: "Audit.DeletedAtBeforeCreatedAt",
            description: "DeletedAt is earlier than CreatedAt.");
    }
}
