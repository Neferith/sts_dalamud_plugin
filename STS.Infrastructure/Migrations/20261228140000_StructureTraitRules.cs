using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sts.Infrastructure.Migrations
{
    /// <summary>
    /// Sépare ce que change un effet de son moment, et une limite d'usage de sa période. Les traits et les compétences
    /// déjà en base sont convertis : l'API lit toute la base au démarrage, avant même un nouvel import.
    /// </summary>
    public partial class StructureTraitRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Activation",
                table: "Traits",
                type: "TEXT",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE Traits SET Activation = json_object('mode', 'Stance', 'label', Stance) WHERE Stance IS NOT NULL;
                """);

            migrationBuilder.Sql("""
                UPDATE Traits SET Effects = (
                    SELECT json_group_array(json(CASE json_extract(value, '$.type')
                        WHEN 'BonusSuccess' THEN json_set(value, '$.type', 'Successes')
                        WHEN 'MalusSuccess' THEN json_set(value, '$.type', 'Successes', '$.value', -json_extract(value, '$.value'))
                        WHEN 'BonusSuccessOnZero' THEN json_set(value, '$.type', 'Successes', '$.trigger', 'OnZero')
                        WHEN 'BonusSuccessOnReroll' THEN json_set(value, '$.type', 'Successes', '$.trigger', 'OnReroll')
                        WHEN 'BonusPalier' THEN json_set(value, '$.type', 'Threshold', '$.value', -json_extract(value, '$.value'), '$.trigger', 'OnReroll')
                        WHEN 'ForceRollMode' THEN json_set(value, '$.type', 'RollMode')
                        WHEN 'BonusRerolls' THEN json_set(value, '$.type', 'Rerolls')
                        ELSE value END))
                    FROM json_each(Traits.Effects));
                """);

            migrationBuilder.Sql($"UPDATE Traits SET UsageLimit = {ConvertLimit("UsageLimit")};");
            migrationBuilder.Sql($"UPDATE Abilities SET UsageLimit = {ConvertLimit("UsageLimit")};");
            migrationBuilder.Sql($"""
                UPDATE Abilities SET Levels = (
                    SELECT json_group_array(json(CASE
                        WHEN json_extract(value, '$.usageLimit') IS NULL THEN value
                        ELSE json_set(value, '$.usageLimit', json({ConvertLimit("json_extract(value, '$.usageLimit')")})) END))
                    FROM json_each(Abilities.Levels));
                """);

            // Pas DropColumn : EF recréerait la table hors transaction, et une coupure laisserait la base à moitié convertie.
            migrationBuilder.Sql("ALTER TABLE Traits DROP COLUMN Stance;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
            => throw new NotSupportedException(
                "Retour en arrière impossible : remettre une copie de la base faite avant cette version.");

        /// <summary>Convertit « TwicePerCombat » en « {"count":2,"per":"Combat"} ». Une limite inconnue disparaît.</summary>
        private static string ConvertLimit(string expression) => $"""
            CASE {expression}
                WHEN 'OncePerCombat' THEN json_object('count', 1, 'per', 'Combat')
                WHEN 'TwicePerCombat' THEN json_object('count', 2, 'per', 'Combat')
                WHEN 'OncePerEvent' THEN json_object('count', 1, 'per', 'Event')
                WHEN 'TwicePerEvent' THEN json_object('count', 2, 'per', 'Event')
                WHEN 'ThreeTimesPerEvent' THEN json_object('count', 3, 'per', 'Event')
                ELSE NULL END
            """;
    }
}
