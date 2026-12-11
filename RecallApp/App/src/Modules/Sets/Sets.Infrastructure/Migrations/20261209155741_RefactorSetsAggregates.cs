using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sets.Infrastructure.Migrations
{
    /// <summary>
    /// Переводит элементы на иерархию типов: дискриминатор остаётся в столбце <c>type</c>,
    /// из содержимого (jsonb) ключ <c>type</c> убирается.
    /// </summary>
    public partial class RefactorSetsAggregates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Столбец payload становится nullable в модели: оба наследника отображаются
            // в один столбец TPH, и EF не может объявить его NOT NULL. Обязательность держит CHECK ниже.
            migrationBuilder.AlterColumn<string>(
                name: "payload",
                schema: "sets",
                table: "elements",
                type: "jsonb",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "jsonb");

            // Тип элемента теперь знает только столбец type: из документа ключ убирается.
            migrationBuilder.Sql("UPDATE sets.elements SET payload = payload - 'type';");

            migrationBuilder.AddCheckConstraint(
                name: "ck_elements_payload_not_null",
                schema: "sets",
                table: "elements",
                sql: "payload IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_elements_payload_not_null",
                schema: "sets",
                table: "elements");

            migrationBuilder.Sql("UPDATE sets.elements SET payload = payload || jsonb_build_object('type', type);");

            migrationBuilder.AlterColumn<string>(
                name: "payload",
                schema: "sets",
                table: "elements",
                type: "jsonb",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "jsonb",
                oldNullable: true);
        }
    }
}
