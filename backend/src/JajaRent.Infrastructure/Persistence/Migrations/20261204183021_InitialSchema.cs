using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace JajaRent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "jajarent");

            migrationBuilder.AlterDatabase().Annotation("Npgsql:PostgresExtension:postgis", ",,");

            migrationBuilder.CreateTable(
                name: "Amenity",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Amenity", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "PromotionPackages",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                    Currency = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    DurationDays = table.Column<int>(type: "integer", nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromotionPackages", x => x.Id);
                    table.CheckConstraint(
                        "CK_Package_Price",
                        "\"AmountMinor\" > 0 AND \"DurationDays\" > 0"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Roles",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    NormalizedName = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    ConcurrencyStamp = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Suspended = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UserName = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    NormalizedUserName = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    Email = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    NormalizedEmail = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    PasswordHash = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    SecurityStamp = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    ConcurrencyStamp = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    PhoneNumber = table.Column<string>(
                        type: "character varying(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "integer", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "WebhookReceipt",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    EventKey = table.Column<string>(
                        type: "character varying(160)",
                        maxLength: 160,
                        nullable: false
                    ),
                    Reference = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ProcessedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    AvailableAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WebhookReceipt", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table
                        .Column<int>(type: "integer", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClaimType = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    ClaimValue = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "jajarent",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AdminAuditLog",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(
                        type: "character varying(80)",
                        maxLength: 80,
                        nullable: false
                    ),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminAuditLog", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminAuditLog_Users_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table
                        .Column<int>(type: "integer", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClaimType = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    ClaimValue = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                schema: "jajarent",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: false
                    ),
                    ProviderKey = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: false
                    ),
                    ProviderDisplayName = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new
                    {
                        x.LoginProvider,
                        x.ProviderKey,
                    });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                schema: "jajarent",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    LoginProvider = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: false
                    ),
                    Name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Value = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new
                    {
                        x.UserId,
                        x.LoginProvider,
                        x.Name,
                    });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Device",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Token = table.Column<string>(type: "text", nullable: false),
                    TokenHash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    Platform = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Device", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Device_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "KycVerification",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    ProviderReference = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ReviewReason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    ProviderCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KycVerification", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KycVerification_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OutboxEvent",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(
                        type: "character varying(80)",
                        maxLength: 80,
                        nullable: false
                    ),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    AvailableAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxEvent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OutboxEvent_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Properties",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(
                        type: "character varying(160)",
                        maxLength: 160,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: false
                    ),
                    PropertyType = table.Column<string>(
                        type: "character varying(80)",
                        maxLength: 80,
                        nullable: false
                    ),
                    ListingType = table.Column<int>(type: "integer", nullable: false),
                    Price = table.Column<decimal>(
                        type: "numeric(20,2)",
                        precision: 20,
                        scale: 2,
                        nullable: false
                    ),
                    Currency = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    RentPeriod = table.Column<int>(type: "integer", nullable: true),
                    Bedrooms = table.Column<int>(type: "integer", nullable: false),
                    Bathrooms = table.Column<int>(type: "integer", nullable: false),
                    AreaSquareMetres = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    ReviewReason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Properties", x => x.Id);
                    table.CheckConstraint(
                        "CK_Property_Numbers",
                        "\"Price\" > 0 AND \"Bedrooms\" >= 0 AND \"Bathrooms\" >= 0 AND \"AreaSquareMetres\" >= 0"
                    );
                    table.CheckConstraint(
                        "CK_Property_RentPeriod",
                        "(\"ListingType\" = 1 AND \"RentPeriod\" IS NOT NULL) OR (\"ListingType\" = 0 AND \"RentPeriod\" IS NULL)"
                    );
                    table.ForeignKey(
                        name: "FK_Properties_Users_OwnerId",
                        column: x => x.OwnerId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "RefreshSession",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    ExpiresAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    RevokedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshSession", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshSession_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "UserProfile",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplayName = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ContactEmail = table.Column<string>(
                        type: "character varying(254)",
                        maxLength: 254,
                        nullable: true
                    ),
                    ContactPhone = table.Column<string>(
                        type: "character varying(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    ShareEmail = table.Column<bool>(type: "boolean", nullable: false),
                    SharePhone = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserProfile", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserProfile_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "UserRoles",
                schema: "jajarent",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_UserRoles_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "jajarent",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_UserRoles_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Notification",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(
                        type: "character varying(80)",
                        maxLength: 80,
                        nullable: false
                    ),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    OutboxId = table.Column<Guid>(type: "uuid", nullable: false),
                    PushSentAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    NextPushAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    PushAttempts = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notification", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Notification_OutboxEvent_OutboxId",
                        column: x => x.OutboxId,
                        principalSchema: "jajarent",
                        principalTable: "OutboxEvent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_Notification_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Favorite",
                schema: "jajarent",
                columns: table => new
                {
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Favorite", x => new { x.ClientId, x.PropertyId });
                    table.ForeignKey(
                        name: "FK_Favorite_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "jajarent",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_Favorite_Users_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Inquiry",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Message = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Inquiry", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Inquiry_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "jajarent",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_Inquiry_Users_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Payments",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                    PackageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reference = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    IdempotencyKey = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                    Currency = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    DurationDays = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    CustomerEmail = table.Column<string>(
                        type: "character varying(254)",
                        maxLength: 254,
                        nullable: false
                    ),
                    CheckoutUrl = table.Column<string>(
                        type: "character varying(2048)",
                        maxLength: 2048,
                        nullable: true
                    ),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.Id);
                    table.CheckConstraint(
                        "CK_Payment_Price",
                        "\"AmountMinor\" > 0 AND \"DurationDays\" > 0"
                    );
                    table.ForeignKey(
                        name: "FK_Payments_PromotionPackages_PackageId",
                        column: x => x.PackageId,
                        principalSchema: "jajarent",
                        principalTable: "PromotionPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_Payments_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "jajarent",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_Payments_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PropertyAmenity",
                schema: "jajarent",
                columns: table => new
                {
                    PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                    AmenityId = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyAmenity", x => new { x.PropertyId, x.AmenityId });
                    table.ForeignKey(
                        name: "FK_PropertyAmenity_Amenity_AmenityId",
                        column: x => x.AmenityId,
                        principalSchema: "jajarent",
                        principalTable: "Amenity",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PropertyAmenity_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "jajarent",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PropertyDocument",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                    StorageKey = table.Column<string>(
                        type: "character varying(512)",
                        maxLength: 512,
                        nullable: false
                    ),
                    ContentType = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ReviewReason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyDocument", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropertyDocument_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "jajarent",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PropertyImage",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                    StorageKey = table.Column<string>(
                        type: "character varying(512)",
                        maxLength: 512,
                        nullable: false
                    ),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    AltText = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyImage", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropertyImage_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "jajarent",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PropertyLocations",
                schema: "jajarent",
                columns: table => new
                {
                    PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Country = table.Column<string>(
                        type: "character varying(80)",
                        maxLength: 80,
                        nullable: false
                    ),
                    Region = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    City = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Neighborhood = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    StreetAddress = table.Column<string>(type: "text", nullable: true),
                    Point = table.Column<Point>(type: "geography (point,4326)", nullable: true),
                    DiscloseExactAddress = table.Column<bool>(type: "boolean", nullable: false),
                    PublicLatitude = table.Column<double>(type: "double precision", nullable: true),
                    PublicLongitude = table.Column<double>(
                        type: "double precision",
                        nullable: true
                    ),
                    PublicPoint = table.Column<Point>(
                        type: "geography (point,4326)",
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyLocations", x => x.PropertyId);
                    table.CheckConstraint(
                        "CK_Location_Area",
                        "length(trim(\"Country\")) > 0 AND length(trim(\"Region\")) > 0 AND length(trim(\"City\")) > 0"
                    );
                    table.ForeignKey(
                        name: "FK_PropertyLocations_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "jajarent",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Report",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    Resolved = table.Column<bool>(type: "boolean", nullable: false),
                    Resolution = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Report", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Report_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "jajarent",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_Report_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "UploadIntent",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    StorageKey = table.Column<string>(
                        type: "character varying(512)",
                        maxLength: 512,
                        nullable: false
                    ),
                    ContentType = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    IsDocument = table.Column<bool>(type: "boolean", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    CompletedId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UploadIntent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UploadIntent_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "jajarent",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_UploadIntent_Users_OwnerId",
                        column: x => x.OwnerId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Conversation",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InquiryId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdvertiserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Conversation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Conversation_Inquiry_InquiryId",
                        column: x => x.InquiryId,
                        principalSchema: "jajarent",
                        principalTable: "Inquiry",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_Conversation_Users_AdvertiserId",
                        column: x => x.AdvertiserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_Conversation_Users_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PropertyPromotion",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    EndsAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    ExpiryNotified = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyPromotion", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropertyPromotion_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "jajarent",
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PropertyPromotion_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "jajarent",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Message",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Body = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    ReadAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    UpdatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Message", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Message_Conversation_ConversationId",
                        column: x => x.ConversationId,
                        principalSchema: "jajarent",
                        principalTable: "Conversation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_Message_Users_SenderId",
                        column: x => x.SenderId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditLog_ActorId",
                schema: "jajarent",
                table: "AdminAuditLog",
                column: "ActorId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditLog_TargetId_CreatedAt",
                schema: "jajarent",
                table: "AdminAuditLog",
                columns: new[] { "TargetId", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Amenity_Name",
                schema: "jajarent",
                table: "Amenity",
                column: "Name",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                schema: "jajarent",
                table: "AspNetRoleClaims",
                column: "RoleId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                schema: "jajarent",
                table: "AspNetUserClaims",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                schema: "jajarent",
                table: "AspNetUserLogins",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Conversation_AdvertiserId",
                schema: "jajarent",
                table: "Conversation",
                column: "AdvertiserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Conversation_ClientId",
                schema: "jajarent",
                table: "Conversation",
                column: "ClientId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Conversation_InquiryId",
                schema: "jajarent",
                table: "Conversation",
                column: "InquiryId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Device_TokenHash",
                schema: "jajarent",
                table: "Device",
                column: "TokenHash",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Device_UserId",
                schema: "jajarent",
                table: "Device",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Favorite_PropertyId",
                schema: "jajarent",
                table: "Favorite",
                column: "PropertyId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Inquiry_ClientId",
                schema: "jajarent",
                table: "Inquiry",
                column: "ClientId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Inquiry_PropertyId_CreatedAt",
                schema: "jajarent",
                table: "Inquiry",
                columns: new[] { "PropertyId", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_KycVerification_Provider_ProviderReference",
                schema: "jajarent",
                table: "KycVerification",
                columns: new[] { "Provider", "ProviderReference" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_KycVerification_UserId_Status",
                schema: "jajarent",
                table: "KycVerification",
                columns: new[] { "UserId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Message_ConversationId_CreatedAt",
                schema: "jajarent",
                table: "Message",
                columns: new[] { "ConversationId", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Message_SenderId",
                schema: "jajarent",
                table: "Message",
                column: "SenderId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Notification_OutboxId",
                schema: "jajarent",
                table: "Notification",
                column: "OutboxId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Notification_PushSentAt_NextPushAt",
                schema: "jajarent",
                table: "Notification",
                columns: new[] { "PushSentAt", "NextPushAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Notification_UserId_CreatedAt",
                schema: "jajarent",
                table: "Notification",
                columns: new[] { "UserId", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OutboxEvent_ProcessedAt_AvailableAt",
                schema: "jajarent",
                table: "OutboxEvent",
                columns: new[] { "ProcessedAt", "AvailableAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OutboxEvent_UserId",
                schema: "jajarent",
                table: "OutboxEvent",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Payments_PackageId",
                schema: "jajarent",
                table: "Payments",
                column: "PackageId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Payments_PropertyId",
                schema: "jajarent",
                table: "Payments",
                column: "PropertyId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Payments_Reference",
                schema: "jajarent",
                table: "Payments",
                column: "Reference",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Payments_UserId_IdempotencyKey",
                schema: "jajarent",
                table: "Payments",
                columns: new[] { "UserId", "IdempotencyKey" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Properties_OwnerId_CreatedAt",
                schema: "jajarent",
                table: "Properties",
                columns: new[] { "OwnerId", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Properties_Status_ListingType_Price",
                schema: "jajarent",
                table: "Properties",
                columns: new[] { "Status", "ListingType", "Price" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PropertyAmenity_AmenityId",
                schema: "jajarent",
                table: "PropertyAmenity",
                column: "AmenityId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PropertyDocument_PropertyId",
                schema: "jajarent",
                table: "PropertyDocument",
                column: "PropertyId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PropertyImage_PropertyId_SortOrder",
                schema: "jajarent",
                table: "PropertyImage",
                columns: new[] { "PropertyId", "SortOrder" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PropertyImage_StorageKey",
                schema: "jajarent",
                table: "PropertyImage",
                column: "StorageKey",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PropertyLocations_City_Region_Country",
                schema: "jajarent",
                table: "PropertyLocations",
                columns: new[] { "City", "Region", "Country" }
            );

            migrationBuilder
                .CreateIndex(
                    name: "IX_PropertyLocations_Point",
                    schema: "jajarent",
                    table: "PropertyLocations",
                    column: "Point"
                )
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder
                .CreateIndex(
                    name: "IX_PropertyLocations_PublicPoint",
                    schema: "jajarent",
                    table: "PropertyLocations",
                    column: "PublicPoint"
                )
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyPromotion_PaymentId",
                schema: "jajarent",
                table: "PropertyPromotion",
                column: "PaymentId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PropertyPromotion_PropertyId_EndsAt",
                schema: "jajarent",
                table: "PropertyPromotion",
                columns: new[] { "PropertyId", "EndsAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RefreshSession_FamilyId",
                schema: "jajarent",
                table: "RefreshSession",
                column: "FamilyId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RefreshSession_TokenHash",
                schema: "jajarent",
                table: "RefreshSession",
                column: "TokenHash",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_RefreshSession_UserId",
                schema: "jajarent",
                table: "RefreshSession",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Report_PropertyId",
                schema: "jajarent",
                table: "Report",
                column: "PropertyId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Report_UserId",
                schema: "jajarent",
                table: "Report",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                schema: "jajarent",
                table: "Roles",
                column: "NormalizedName",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_UploadIntent_OwnerId",
                schema: "jajarent",
                table: "UploadIntent",
                column: "OwnerId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UploadIntent_PropertyId",
                schema: "jajarent",
                table: "UploadIntent",
                column: "PropertyId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UploadIntent_StorageKey",
                schema: "jajarent",
                table: "UploadIntent",
                column: "StorageKey",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserProfile_UserId",
                schema: "jajarent",
                table: "UserProfile",
                column: "UserId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_RoleId",
                schema: "jajarent",
                table: "UserRoles",
                column: "RoleId"
            );

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                schema: "jajarent",
                table: "Users",
                column: "NormalizedEmail",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Users_PhoneNumber",
                schema: "jajarent",
                table: "Users",
                column: "PhoneNumber",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                schema: "jajarent",
                table: "Users",
                column: "NormalizedUserName",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_WebhookReceipt_ProcessedAt_AvailableAt",
                schema: "jajarent",
                table: "WebhookReceipt",
                columns: new[] { "ProcessedAt", "AvailableAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_WebhookReceipt_Provider_EventKey",
                schema: "jajarent",
                table: "WebhookReceipt",
                columns: new[] { "Provider", "EventKey" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AdminAuditLog", schema: "jajarent");

            migrationBuilder.DropTable(name: "AspNetRoleClaims", schema: "jajarent");

            migrationBuilder.DropTable(name: "AspNetUserClaims", schema: "jajarent");

            migrationBuilder.DropTable(name: "AspNetUserLogins", schema: "jajarent");

            migrationBuilder.DropTable(name: "AspNetUserTokens", schema: "jajarent");

            migrationBuilder.DropTable(name: "Device", schema: "jajarent");

            migrationBuilder.DropTable(name: "Favorite", schema: "jajarent");

            migrationBuilder.DropTable(name: "KycVerification", schema: "jajarent");

            migrationBuilder.DropTable(name: "Message", schema: "jajarent");

            migrationBuilder.DropTable(name: "Notification", schema: "jajarent");

            migrationBuilder.DropTable(name: "PropertyAmenity", schema: "jajarent");

            migrationBuilder.DropTable(name: "PropertyDocument", schema: "jajarent");

            migrationBuilder.DropTable(name: "PropertyImage", schema: "jajarent");

            migrationBuilder.DropTable(name: "PropertyLocations", schema: "jajarent");

            migrationBuilder.DropTable(name: "PropertyPromotion", schema: "jajarent");

            migrationBuilder.DropTable(name: "RefreshSession", schema: "jajarent");

            migrationBuilder.DropTable(name: "Report", schema: "jajarent");

            migrationBuilder.DropTable(name: "UploadIntent", schema: "jajarent");

            migrationBuilder.DropTable(name: "UserProfile", schema: "jajarent");

            migrationBuilder.DropTable(name: "UserRoles", schema: "jajarent");

            migrationBuilder.DropTable(name: "WebhookReceipt", schema: "jajarent");

            migrationBuilder.DropTable(name: "Conversation", schema: "jajarent");

            migrationBuilder.DropTable(name: "OutboxEvent", schema: "jajarent");

            migrationBuilder.DropTable(name: "Amenity", schema: "jajarent");

            migrationBuilder.DropTable(name: "Payments", schema: "jajarent");

            migrationBuilder.DropTable(name: "Roles", schema: "jajarent");

            migrationBuilder.DropTable(name: "Inquiry", schema: "jajarent");

            migrationBuilder.DropTable(name: "PromotionPackages", schema: "jajarent");

            migrationBuilder.DropTable(name: "Properties", schema: "jajarent");

            migrationBuilder.DropTable(name: "Users", schema: "jajarent");
        }
    }
}
