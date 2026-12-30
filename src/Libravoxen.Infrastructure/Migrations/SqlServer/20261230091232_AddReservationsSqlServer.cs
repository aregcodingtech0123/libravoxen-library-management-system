using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Libravoxen.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddReservationsSqlServer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BookReservationCounters",
                columns: table => new
                {
                    BookId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NextTicket = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookReservationCounters", x => x.BookId);
                    table.ForeignKey(
                        name: "FK_BookReservationCounters_Books_BookId",
                        column: x => x.BookId,
                        principalTable: "Books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Reservations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookCopyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignedBookCopyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    QueueTicket = table.Column<long>(type: "bigint", nullable: false),
                    ReservedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReadyAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PickupDeadlineUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FulfilledLoanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CancelledBy = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    CancelledByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiredByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reservations", x => x.Id);
                    table.CheckConstraint("CK_Reservations_AssignedBookCopyId", "([AssignedBookCopyId] IS NULL) OR ([Status] IN ('ReadyForPickup','Completed','Cancelled','Expired'))");
                    table.CheckConstraint("CK_Reservations_Status", "[Status] IN ('Pending','ReadyForPickup','Completed','Cancelled','Expired')");
                    table.CheckConstraint("CK_Reservations_StatusColumns", "(\n  ([Status] = 'Pending' AND [BookCopyId] IS NULL AND [ReadyAtUtc] IS NULL AND [PickupDeadlineUtc] IS NULL\n    AND [CompletedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL AND [ExpiredAtUtc] IS NULL AND [FulfilledLoanId] IS NULL)\n  OR\n  ([Status] = 'ReadyForPickup' AND [BookCopyId] IS NOT NULL AND [ReadyAtUtc] IS NOT NULL AND [PickupDeadlineUtc] IS NOT NULL\n    AND [CompletedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL AND [ExpiredAtUtc] IS NULL AND [FulfilledLoanId] IS NULL)\n  OR\n  ([Status] = 'Completed' AND [BookCopyId] IS NOT NULL AND [FulfilledLoanId] IS NOT NULL AND [CompletedAtUtc] IS NOT NULL\n    AND [CancelledAtUtc] IS NULL AND [ExpiredAtUtc] IS NULL)\n  OR\n  ([Status] = 'Cancelled' AND [CancelledAtUtc] IS NOT NULL AND [CancelledBy] IS NOT NULL\n    AND [BookCopyId] IS NULL AND [ExpiredAtUtc] IS NULL AND [CompletedAtUtc] IS NULL AND [FulfilledLoanId] IS NULL)\n  OR\n  ([Status] = 'Expired' AND [ExpiredAtUtc] IS NOT NULL\n    AND [BookCopyId] IS NULL AND [CancelledAtUtc] IS NULL AND [CompletedAtUtc] IS NULL AND [FulfilledLoanId] IS NULL)\n)");
                    table.ForeignKey(
                        name: "FK_Reservations_AspNetUsers_CancelledByUserId",
                        column: x => x.CancelledByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reservations_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reservations_AspNetUsers_ExpiredByUserId",
                        column: x => x.ExpiredByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reservations_BookCopies_AssignedBookCopyId",
                        column: x => x.AssignedBookCopyId,
                        principalTable: "BookCopies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reservations_BookCopies_BookCopyId",
                        column: x => x.BookCopyId,
                        principalTable: "BookCopies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reservations_Books_BookId",
                        column: x => x.BookId,
                        principalTable: "Books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reservations_Loans_FulfilledLoanId",
                        column: x => x.FulfilledLoanId,
                        principalTable: "Loans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reservations_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_AssignedBookCopyId",
                table: "Reservations",
                column: "AssignedBookCopyId");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_Book_QueueTicket",
                table: "Reservations",
                columns: new[] { "BookId", "QueueTicket" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_Book_Status_Ticket",
                table: "Reservations",
                columns: new[] { "BookId", "Status", "QueueTicket" });

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_BookCopy_Ready",
                table: "Reservations",
                column: "BookCopyId",
                unique: true,
                filter: "[Status] = 'ReadyForPickup'");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_CancelledByUserId",
                table: "Reservations",
                column: "CancelledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_CreatedByUserId",
                table: "Reservations",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_ExpiredByUserId",
                table: "Reservations",
                column: "ExpiredByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_FulfilledLoanId",
                table: "Reservations",
                column: "FulfilledLoanId",
                unique: true,
                filter: "[FulfilledLoanId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_Member_Book_Active",
                table: "Reservations",
                columns: new[] { "MemberId", "BookId" },
                unique: true,
                filter: "[Status] IN ('Pending', 'ReadyForPickup')");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_Member_Status",
                table: "Reservations",
                columns: new[] { "MemberId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_PickupDeadline",
                table: "Reservations",
                column: "PickupDeadlineUtc",
                filter: "[Status] = 'ReadyForPickup'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BookReservationCounters");

            migrationBuilder.DropTable(
                name: "Reservations");
        }
    }
}
