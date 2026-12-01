using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Attendance.Core.Migrations
{
    /// <inheritdoc />
    public partial class AddLeaveApplicationRowVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "attendance",
                table: "LeaveApplications",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0])
                .Annotation("Relational:ColumnOrder", 10);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "attendance",
                table: "LeaveApplications");
        }
    }
}
