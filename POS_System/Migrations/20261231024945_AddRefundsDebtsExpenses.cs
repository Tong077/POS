using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace POS_System.Migrations
{
    /// <inheritdoc />
    public partial class AddRefundsDebtsExpenses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Debt",
                table: "sales",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundedAmount",
                table: "sales",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundedTax",
                table: "sales",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundedQuantity",
                table: "saleDetails",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "CustomerPayments",
                columns: table => new
                {
                    CustomerPaymentId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CashierName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CashShiftId = table.Column<int>(type: "int", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    ExchangeRate = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerPayments", x => x.CustomerPaymentId);
                    table.ForeignKey(
                        name: "FK_CustomerPayments_customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "customers",
                        principalColumn: "CustomerId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Expenses",
                columns: table => new
                {
                    ExpenseId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Date = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ExchangeRate = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CashierName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CashShiftId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Expenses", x => x.ExpenseId);
                });

            migrationBuilder.CreateTable(
                name: "SaleRefunds",
                columns: table => new
                {
                    SaleRefundId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SaleId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CashShiftId = table.Column<int>(type: "int", nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    ExchangeRate = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DebtAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CashAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Points = table.Column<int>(type: "int", nullable: false),
                    Items = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleRefunds", x => x.SaleRefundId);
                    table.ForeignKey(
                        name: "FK_SaleRefunds_sales_SaleId",
                        column: x => x.SaleId,
                        principalTable: "sales",
                        principalColumn: "SaleID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_CashShiftId",
                table: "CustomerPayments",
                column: "CashShiftId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_CreatedAt",
                table: "CustomerPayments",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_CustomerId",
                table: "CustomerPayments",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_CashShiftId",
                table: "Expenses",
                column: "CashShiftId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_Date",
                table: "Expenses",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_SaleRefunds_CashShiftId",
                table: "SaleRefunds",
                column: "CashShiftId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleRefunds_CreatedAt",
                table: "SaleRefunds",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SaleRefunds_SaleId",
                table: "SaleRefunds",
                column: "SaleId");

            // Sales that were refunded before this update: the cash drawer and the reports read them from the new places now
            migrationBuilder.Sql(@"EXEC(N'
INSERT INTO SaleRefunds (SaleId, CreatedAt, UserId, CashShiftId, Currency, ExchangeRate, Amount, DebtAmount, CashAmount, Points, Reason)
SELECT SaleID, ISNULL(RefundedAt, SaleDate), LEFT(RefundedByUserId, 450), RefundShiftId, LEFT(ISNULL(Currency, ''USD''), 3), ExchangeRate, ISNULL(TotalAmount, 0), 0,
       CASE WHEN PaymentMethod = ''Cash'' THEN ISNULL(TotalAmount, 0) ELSE 0 END, PointsUsed - PointsEarned, RefundReason
FROM sales WHERE Status = ''Refunded'';
UPDATE sales SET RefundedAmount = ISNULL(TotalAmount, 0), RefundedTax = TaxAmount, RefundedAt = ISNULL(RefundedAt, SaleDate) WHERE Status = ''Refunded'';
UPDATE d SET RefundedQuantity = ISNULL(d.Quantity, 0) FROM saleDetails d JOIN sales s ON s.SaleID = d.SaleID WHERE s.Status = ''Refunded'';')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerPayments");

            migrationBuilder.DropTable(
                name: "Expenses");

            migrationBuilder.DropTable(
                name: "SaleRefunds");

            migrationBuilder.DropColumn(
                name: "Debt",
                table: "sales");

            migrationBuilder.DropColumn(
                name: "RefundedAmount",
                table: "sales");

            migrationBuilder.DropColumn(
                name: "RefundedTax",
                table: "sales");

            migrationBuilder.DropColumn(
                name: "RefundedQuantity",
                table: "saleDetails");
        }
    }
}
