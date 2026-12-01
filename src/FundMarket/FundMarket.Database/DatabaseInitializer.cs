using System.Data;
using Microsoft.EntityFrameworkCore;

namespace FundMarket.Database;

public static class DatabaseInitializer
{
    public static void EnsureInitialized(StockMarketContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        EnsureTickersSchema(context);
        EnsureAssetPurchasesSchema(context);
        EnsureAssetSalesSchema(context);
        EnsureAISettingsSchema(context);
    }

    private static void EnsureTickersSchema(StockMarketContext context)
    {
        context.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS "Tickers" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Tickers" PRIMARY KEY,
                "Name" TEXT NOT NULL,
                "IsIgnored" INTEGER NULL,
                "ExpectedPercent" TEXT NULL
            );
            """);
        var existingColumns = GetTableColumns(context, "Tickers");
        if (!existingColumns.Contains("Name"))
        {
            context.Database.ExecuteSqlRaw(
                """ALTER TABLE "Tickers" ADD COLUMN "Name" TEXT NOT NULL DEFAULT '';""");
        }
        if (!existingColumns.Contains("IsIgnored"))
        {
            context.Database.ExecuteSqlRaw(
                """ALTER TABLE "Tickers" ADD COLUMN "IsIgnored" INTEGER NULL;""");
        }
        if (!existingColumns.Contains("ExpectedPercent"))
        {
            context.Database.ExecuteSqlRaw(
                """ALTER TABLE "Tickers" ADD COLUMN "ExpectedPercent" TEXT NULL;""");
        }
    }

    private static void EnsureAssetPurchasesSchema(StockMarketContext context)
    {
        context.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS "AssetPurchases" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_AssetPurchases" PRIMARY KEY,
                "Ticker" TEXT NULL,
                "Date" TEXT NOT NULL,
                "Price" TEXT NOT NULL,
                "Qty" TEXT NOT NULL
            );
            """);
    }

    private static void EnsureAssetSalesSchema(StockMarketContext context)
    {
        context.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS "AssetSales" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_AssetSales" PRIMARY KEY,
                "Ticker" TEXT NULL,
                "Date" TEXT NOT NULL,
                "Price" TEXT NOT NULL,
                "Qty" TEXT NOT NULL
            );
            """);
    }

    private static void EnsureAISettingsSchema(StockMarketContext context)
    {
        context.Database.ExecuteSqlRaw(
            """
            CREATE TABLE IF NOT EXISTS "AISettings" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_AISettings" PRIMARY KEY,
                "Provider" TEXT NOT NULL DEFAULT 'OpenAI',
                "ApiKey" TEXT NOT NULL DEFAULT '',
                "Model" TEXT NOT NULL DEFAULT 'gpt-4o-mini',
                "RiskTolerancePercent" TEXT NOT NULL DEFAULT '10'
            );
            """);
        var existingColumns = GetTableColumns(context, "AISettings");
        if (!existingColumns.Contains("Provider"))
        {
            context.Database.ExecuteSqlRaw(
                """ALTER TABLE "AISettings" ADD COLUMN "Provider" TEXT NOT NULL DEFAULT 'OpenAI';""");
        }
        if (!existingColumns.Contains("ApiKey"))
        {
            context.Database.ExecuteSqlRaw(
                """ALTER TABLE "AISettings" ADD COLUMN "ApiKey" TEXT NOT NULL DEFAULT '';""");
        }
        if (!existingColumns.Contains("Model"))
        {
            context.Database.ExecuteSqlRaw(
                """ALTER TABLE "AISettings" ADD COLUMN "Model" TEXT NOT NULL DEFAULT 'gpt-4o-mini';""");
        }
        if (!existingColumns.Contains("RiskTolerancePercent"))
        {
            context.Database.ExecuteSqlRaw(
                """ALTER TABLE "AISettings" ADD COLUMN "RiskTolerancePercent" TEXT NOT NULL DEFAULT '10';""");
        }
    }

    private static HashSet<string> GetTableColumns(StockMarketContext context, string tableName)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var connection = context.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            connection.Open();
        }
        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info(\"{tableName}\");";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (!reader.IsDBNull(1))
                {
                    columns.Add(reader.GetString(1));
                }
            }
        }
        finally
        {
            if (shouldClose)
            {
                connection.Close();
            }
        }
        return columns;
    }
}
