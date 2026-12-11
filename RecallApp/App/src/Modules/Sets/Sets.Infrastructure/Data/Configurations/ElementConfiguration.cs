using Common.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sets.Application.Elements;
using Sets.Domain.Elements;
using Sets.Domain.Sets;

namespace Sets.Infrastructure.Data.Configurations;

/// <summary>
/// Настраивает общую для всех типов часть хранения агрегата элемента в таблице <c>sets.elements</c>.
/// </summary>
/// <remarks>
/// <para>Иерархия типов хранится в одной таблице (TPH):
/// столбец <c>type</c> - дискриминатор,
/// содержимое каждого наследника - тот же столбец <c>payload</c> (jsonb) через свой конвертер
/// (правило наследника - в его конфигурации).</para>
/// </remarks>
internal sealed class ElementConfiguration : IEntityTypeConfiguration<Element>
{
    public void Configure(EntityTypeBuilder<Element> builder)
    {
        builder.ToTable("elements", table =>
            table.HasCheckConstraint("ck_elements_payload_not_null", "payload IS NOT NULL"));
        builder.HasKey(element => element.Id);

        builder.Property(element => element.Id)
            .HasColumnName("id")
            .HasConversion(SetsConverters.ElementIdConverter);

        builder.Property(element => element.SetId)
            .HasColumnName("set_id")
            .HasConversion(SetsConverters.SetIdConverter)
            .IsRequired();

        // Колонка type - дискриминатор TPH.
        // В домене свойства нет: тип элемента задаёт класс наследника, поэтому колонка отображена как теневое свойство.
        builder.Property<string>("type").HasMaxLength(32);
        builder.HasDiscriminator<string>("type")
            .HasValue<FlashcardElement>(ElementTypes.Flashcard)
            .HasValue<TextInputElement>(ElementTypes.TextInput)
            .HasValue<NumberInputElement>(ElementTypes.NumberInput);

        // Строки сортируются побайтово (COLLATE "C"), чтобы правильно работало сравнение
        builder.Property(element => element.Position)
            .HasColumnName("position")
            .HasColumnType("text")
            .UseCollation("C")
            .HasConversion(SetsConverters.PositionConverter)
            .IsRequired();

        // Временные метки, глобальный фильтр мягкого удаления и токен конкурентности:
        // правка и удаление проверяют, что элемент не менялся с момента чтения.
        builder.OwnsAudit()
            .Property(audit => audit.UpdatedAt)
            .IsConcurrencyToken();

        // Элемент не может существовать вне набора
        builder.HasOne<Set>()
            .WithMany()
            .HasForeignKey(element => element.SetId)
            .OnDelete(DeleteBehavior.Cascade) // с удалением набора удаляем и привязанные к нему элементы
            .HasConstraintName("fk_elements_sets_set_id");

        // Уникальные ранги среди активных элементов: конфликт ловится базой, а не логикой.
        builder.HasIndex(element => new { element.SetId, element.Position })
            .IsUnique()
            .HasDatabaseName("ux_elements_set_id_position")
            .HasFilter("deleted_at IS NULL");

        // Курсорная выдача в порядке (position, id) (ADR 0039).
        builder.HasIndex(element => new { element.SetId, element.Position, element.Id })
            .HasDatabaseName("ix_elements_set_id_position_id")
            .HasFilter("deleted_at IS NULL");
    }
}

/// <summary>
/// Настраивает хранение содержимого флеш-карточки в столбце <c>payload</c>.
/// </summary>
internal sealed class FlashcardElementConfiguration : IEntityTypeConfiguration<FlashcardElement>
{
    public void Configure(EntityTypeBuilder<FlashcardElement> builder) =>
        builder.Property(element => element.Payload)
            .HasColumnName("payload")
            .HasColumnType("jsonb")
            .HasConversion(PayloadConverters.FlashcardPayloadConverter);
}

/// <summary>
/// Настраивает хранение содержимого элемента «ввод текстового ответа» в столбце <c>payload</c>.
/// </summary>
internal sealed class TextInputElementConfiguration : IEntityTypeConfiguration<TextInputElement>
{
    public void Configure(EntityTypeBuilder<TextInputElement> builder) =>
        builder.Property(element => element.Payload)
            .HasColumnName("payload")
            .HasColumnType("jsonb")
            .HasConversion(PayloadConverters.TextInputPayloadConverter);
}

/// <summary>
/// Настраивает хранение содержимого элемента «ввод числа» в столбце <c>payload</c>.
/// </summary>
internal sealed class NumberInputElementConfiguration : IEntityTypeConfiguration<NumberInputElement>
{
    public void Configure(EntityTypeBuilder<NumberInputElement> builder) =>
        builder.Property(element => element.Payload)
            .HasColumnName("payload")
            .HasColumnType("jsonb")
            .HasConversion(PayloadConverters.NumberInputPayloadConverter);
}
