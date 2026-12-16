using System.Reflection;
using Common.Domain;
using Sets.Domain;
using Sets.Domain.Elements;
using Sets.Domain.Sets;

namespace Tests.Integration.Sets.Domain;

/// <summary>
/// Агрегаты набора и элементов после рефакторинга: создание с аудитором, замена содержимого
/// с проверкой версии, идемпотентное удаление и лимит элементов.
/// </summary>
public sealed class SetAggregatesTests
{
    private static readonly SetId SetId = SetId.New();

    private static readonly DateTimeOffset Now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FlashcardElement_Create_FillsAuditAndPosition()
    {
        var position = Position.Create("0|000001:").Value;

        var element = FlashcardElement.Create(
            SetId, position, FlashcardPayload.Create("кот", "cat").Value, Now).Value;

        Assert.NotEqual(ElementId.Empty, element.Id);
        Assert.Equal(SetId, element.SetId);
        Assert.Equal(position, element.Position);
        Assert.Equal(Now, element.Audit.CreatedAt);
        Assert.Equal(Now, element.Audit.UpdatedAt);
        Assert.Null(element.Audit.DeletedAt);
        Assert.False(element.Audit.IsDeleted);
    }

    [Fact]
    public void FlashcardElement_ReplaceContent_NewContent_BumpsUpdatedAt()
    {
        var element = FlashcardElement.Create(
            SetId, Position.Create("0|a:").Value, FlashcardPayload.Create("кот", "cat").Value, Now).Value;

        var result = element.ReplaceContent(FlashcardPayload.Create("пёс", "dog").Value, knownUpdatedAtUtc: null, Now.AddMinutes(5));

        Assert.False(result.IsError);
        Assert.Equal("пёс", element.Payload.Term.Value);
        Assert.Equal(Now, element.Audit.CreatedAt);
        Assert.Equal(Now.AddMinutes(5), element.Audit.UpdatedAt);
    }

    [Fact]
    public void FlashcardElement_ReplaceContent_SameContent_KeepsUpdatedAt()
    {
        var element = FlashcardElement.Create(
            SetId, Position.Create("0|a:").Value, FlashcardPayload.Create("кот", "cat").Value, Now).Value;

        var result = element.ReplaceContent(element.Payload, knownUpdatedAtUtc: null, Now.AddMinutes(5));

        Assert.False(result.IsError);
        Assert.Equal(Now, element.Audit.UpdatedAt);
    }

    [Fact]
    public void FlashcardElement_ReplaceContent_StaleVersion_IsRejected()
    {
        var element = FlashcardElement.Create(
            SetId, Position.Create("0|a:").Value, FlashcardPayload.Create("кот", "cat").Value, Now).Value;
        element.ReplaceContent(FlashcardPayload.Create("пёс", "dog").Value, knownUpdatedAtUtc: null, Now.AddMinutes(5));

        var result = element.ReplaceContent(
            FlashcardPayload.Create("мышь", "mouse").Value, knownUpdatedAtUtc: Now, Now.AddMinutes(10));

        Assert.Equal("Element.StaleVersion", result.FirstError.Code);
        Assert.Equal("пёс", element.Payload.Term.Value);
    }

    [Fact]
    public void FlashcardElement_MoveTo_ChangesPositionOnly()
    {
        var element = FlashcardElement.Create(
            SetId, Position.Create("0|a:").Value, FlashcardPayload.Create("кот", "cat").Value, Now).Value;

        element.MoveTo(Position.Create("0|b:").Value);

        Assert.Equal("0|b:", element.Position.Value);
        Assert.Equal(Now, element.Audit.UpdatedAt);
    }

    [Fact]
    public void FlashcardElement_MarkDeleted_IsIdempotentAndChecksVersion()
    {
        var element = FlashcardElement.Create(
            SetId, Position.Create("0|a:").Value, FlashcardPayload.Create("кот", "cat").Value, Now).Value;

        Assert.False(element.MarkDeleted(Now.AddMinutes(1)).IsError);
        var deletedAt = element.Audit.DeletedAt;
        Assert.Equal(Now.AddMinutes(1), deletedAt);
        Assert.Equal(Now.AddMinutes(1), element.Audit.UpdatedAt);
        Assert.True(element.Audit.IsDeleted);

        Assert.False(element.MarkDeleted(Now.AddMinutes(2)).IsError);
        Assert.Equal(deletedAt, element.Audit.DeletedAt);
        Assert.Equal(Now.AddMinutes(1), element.Audit.UpdatedAt);

        var stale = element.MarkDeleted(Now.AddMinutes(2), knownUpdatedAtUtc: Now);
        Assert.Equal("Element.StaleVersion", stale.FirstError.Code);
    }

    [Fact]
    public void TextInputElement_Create_AndReplaceContent()
    {
        var element = TextInputElement.Create(
            SetId, Position.Create("0|a:").Value,
            TextInputPayload.Create("Столица Франции?", ["Париж"], TextInputMatchingRule.Exact).Value, Now).Value;

        var result = element.ReplaceContent(
            TextInputPayload.Create("Столица Италии?", ["Рим"]).Value, knownUpdatedAtUtc: Now, Now.AddMinutes(1));

        Assert.False(result.IsError);
        Assert.Equal("Столица Италии?", element.Payload.Question.Value);
        Assert.Equal(TextInputMatchingRule.IgnoreCase, element.Payload.MatchingRule);
        Assert.Equal(Now.AddMinutes(1), element.Audit.UpdatedAt);
    }

    [Fact]
    public void Set_Create_RequiresOwner()
    {
        var noOwner = Set.Create(Guid.Empty, SetTitle.Create("Набор").Value, SetDescription.Create(string.Empty).Value, Now);

        Assert.Equal("Set.UserUnresolved", noOwner.FirstError.Code);
        Assert.False(Set.Create(Guid.NewGuid(), SetTitle.Create("Набор").Value, SetDescription.Create(string.Empty).Value, Now).IsError);
    }

    /// <summary>Инварианты полей проверяет сам value object: агрегат их не дублирует.</summary>
    [Fact]
    public void SetTitle_AndDescription_AreValidatedByValueObjects()
    {
        Assert.Equal("Set.TitleRequired", SetTitle.Create("  ").FirstError.Code);
        Assert.Equal("Set.TitleTooLong", SetTitle.Create(new string('a', SetConstraints.TitleMaxLength + 1)).FirstError.Code);
        Assert.False(SetDescription.Create(string.Empty).IsError);
    }

    [Fact]
    public void Set_Replace_ChangesContentAndBumpsUpdatedAtOnlyOnChange()
    {
        var set = Set.Create(Guid.NewGuid(), SetTitle.Create("Набор").Value, SetDescription.Create("Описание").Value, Now).Value;

        var same = set.Replace(SetTitle.Create(" Набор ").Value, SetDescription.Create("Описание").Value, knownUpdatedAtUtc: null, Now.AddMinutes(1));
        Assert.False(same.IsError);
        Assert.Equal(Now, set.Audit.UpdatedAt);

        var changed = set.Replace(SetTitle.Create("Другой").Value, SetDescription.Create(string.Empty).Value, knownUpdatedAtUtc: Now, Now.AddMinutes(2));
        Assert.False(changed.IsError);
        Assert.Equal("Другой", set.Title.Value);
        // Пустое описание хранится пустой строкой, а не null.
        Assert.Equal("", set.Description.Value);
        Assert.Equal(Now.AddMinutes(2), set.Audit.UpdatedAt);

        var stale = set.Replace(SetTitle.Create("Ещё").Value, SetDescription.Create(string.Empty).Value, knownUpdatedAtUtc: Now.AddMinutes(1), Now.AddMinutes(3));
        Assert.Equal("Set.StaleVersion", stale.FirstError.Code);
        Assert.Equal("Другой", set.Title.Value);
    }

    [Fact]
    public void Set_MarkDeleted_IsIdempotent()
    {
        var set = Set.Create(Guid.NewGuid(), SetTitle.Create("Набор").Value, SetDescription.Create(string.Empty).Value, Now).Value;

        Assert.False(set.MarkDeleted(Now.AddMinutes(1)).IsError);
        var deletedAt = set.Audit.DeletedAt;

        Assert.False(set.MarkDeleted(Now.AddMinutes(2)).IsError);
        Assert.Equal(deletedAt, set.Audit.DeletedAt);
        Assert.Equal(Now.AddMinutes(1), set.Audit.UpdatedAt);
    }

    [Fact]
    public void Set_EnsureCanAddElement_RejectsFullSet()
    {
        var set = Set.Create(Guid.NewGuid(), SetTitle.Create("Набор").Value, SetDescription.Create(string.Empty).Value, Now).Value;

        Assert.False(set.EnsureCanAddElement(SetConstraints.MaxElements - 1).IsError);

        var full = set.EnsureCanAddElement(SetConstraints.MaxElements);
        Assert.Equal("Set.ElementLimitReached", full.FirstError.Code);
        Assert.Equal(SetConstraints.MaxElements, full.FirstError.Metadata!["max"]);
    }

    [Fact]
    public void AuditMetadata_Lifecycle_KeepsInvariants()
    {
        var created = AuditMetadata.Create(Now);
        Assert.Equal(Now, created.CreatedAt);
        Assert.Equal(Now, created.UpdatedAt);
        Assert.Null(created.DeletedAt);
        Assert.False(created.IsDeleted);

        var updated = created.MarkUpdated(Now.AddMinutes(1));
        Assert.Equal(Now, updated.CreatedAt);
        Assert.Equal(Now.AddMinutes(1), updated.UpdatedAt);

        var deleted = updated.MarkDeleted(Now.AddMinutes(2));
        Assert.Equal(Now.AddMinutes(2), deleted.DeletedAt);
        Assert.Equal(Now.AddMinutes(2), deleted.UpdatedAt);
        Assert.True(deleted.IsDeleted);
        Assert.Same(deleted, deleted.MarkDeleted(Now.AddMinutes(3)));

        Assert.Equal("Audit.UpdatedAtBeforeCreatedAt", CommonErrors.Audit.UpdatedBeforeCreated.Code);
        Assert.Equal("Audit.DeletedAtBeforeCreatedAt", CommonErrors.Audit.DeletedBeforeCreated.Code);
    }

    /// <summary>Момент раньше создания невозможен: его даёт только сломанный источник времени, поэтому - исключение.</summary>
    [Fact]
    public void AuditMetadata_MomentBeforeCreated_Throws()
    {
        var created = AuditMetadata.Create(Now);

        var updated = Assert.Throws<InvalidOperationException>(() => created.MarkUpdated(Now.AddMinutes(-1)));
        Assert.Contains(CommonErrors.Audit.UpdatedBeforeCreated.Code, updated.Message);

        // Удаление раньше создания нарушает сначала порядок CreatedAt -> UpdatedAt.
        Assert.Throws<InvalidOperationException>(() => created.MarkDeleted(Now.AddMinutes(-1)));
    }

    /// <summary>Конструктор единственный: Entity Framework Core вызывает его при чтении из БД.</summary>
    [Fact]
    public void AuditMetadata_RestoredWithBrokenOrder_Throws()
    {
        var constructor = typeof(AuditMetadata).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            null,
            [typeof(DateTimeOffset), typeof(DateTimeOffset), typeof(DateTimeOffset?)],
            null);
        Assert.NotNull(constructor);

        var exception = Assert.Throws<TargetInvocationException>(
            () => constructor.Invoke([Now.AddMinutes(1), Now, null]));

        var inner = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Contains(CommonErrors.Audit.UpdatedBeforeCreated.Code, inner.Message);

        var deletedBeforeCreated = Assert.Throws<TargetInvocationException>(
            () => constructor.Invoke([Now, Now, Now.AddMinutes(-1)]));
        Assert.Contains(
            CommonErrors.Audit.DeletedBeforeCreated.Code,
            Assert.IsType<InvalidOperationException>(deletedBeforeCreated.InnerException).Message);
    }

    /// <summary>
    /// Конструктора без параметров нет: иначе Entity Framework Core выбрал бы его при чтении из БД,
    /// и проверки конструктора не выполнялись бы.
    /// </summary>
    [Theory]
    [InlineData(typeof(AuditMetadata))]
    [InlineData(typeof(Set))]
    [InlineData(typeof(FlashcardElement))]
    [InlineData(typeof(TextInputElement))]
    public void Entities_HaveNoParameterlessConstructor(Type type)
    {
        var constructors = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        Assert.DoesNotContain(constructors, constructor => constructor.GetParameters().Length == 0);
    }
}
