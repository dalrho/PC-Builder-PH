using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using PcBuilder.Core.Models;
using PcBuilder.Data.Catalog;

namespace PcBuilder.Web.Infrastructure;

public static class CatalogImportCommand
{
    public static async Task<int> RunAsync(string[] args)
    {
        var dataDirectory = args.Length > 0 ? Path.GetFullPath(args[0]) : FindDataDirectory();

        if (!Directory.Exists(dataDirectory))
        {
            Console.Error.WriteLine($"Catalog CSV directory not found: {dataDirectory}");
            return 2;
        }

        var connectionValue = Environment.GetEnvironmentVariable("SUPABASE_IMPORT_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionValue))
        {
            Console.Error.WriteLine($"Catalog CSVs found at {dataDirectory}.");
            Console.Error.WriteLine("Set SUPABASE_IMPORT_CONNECTION_STRING to the Supabase PostgreSQL URI before running this importer.");
            return 2;
        }

        var report = new CatalogLoader().Load(dataDirectory);
        if (report.HasErrors)
        {
            foreach (var issue in report.Issues.Where(issue => issue.Severity == CatalogIssueSeverity.Error))
            {
                Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
            }
            return 1;
        }

        var connectionString = NormalizePostgresUri(connectionValue);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        try
        {
            await UpsertCategoriesAsync(connection, transaction);

            foreach (var store in report.Data.Stores)
            {
                await using var command = new NpgsqlCommand("""
                    insert into public.stores (name, website, logo_file, notes)
                    values (@name, @website, @logo_file, @notes)
                    on conflict (name) do update set
                        website = excluded.website,
                        logo_file = excluded.logo_file,
                        notes = excluded.notes,
                        updated_at = now();
                    """, connection, transaction);
                command.Parameters.AddWithValue("name", store.Name);
                command.Parameters.AddWithValue("website", store.Website);
                command.Parameters.AddWithValue("logo_file", store.LogoFile);
                command.Parameters.AddWithValue("notes", store.Notes);
                await command.ExecuteNonQueryAsync();
            }

            foreach (var part in report.Data.Parts)
            {
                var category = CategoryFor(part);
                var specifications = JsonSerializer.Serialize(part, part.GetType());
                await using var command = new NpgsqlCommand("""
                    insert into public.parts
                        (id, category_slug, brand, name, image_file, image_source_url, spec_source_url, specifications)
                    values
                        (@id, @category_slug, @brand, @name, @image_file, @image_source_url, @spec_source_url, @specifications)
                    on conflict (id) do update set
                        category_slug = excluded.category_slug,
                        brand = excluded.brand,
                        name = excluded.name,
                        image_file = excluded.image_file,
                        image_source_url = excluded.image_source_url,
                        spec_source_url = excluded.spec_source_url,
                        specifications = excluded.specifications,
                        updated_at = now();
                    """, connection, transaction);
                command.Parameters.AddWithValue("id", part.Id);
                command.Parameters.AddWithValue("category_slug", category);
                command.Parameters.AddWithValue("brand", part.Brand);
                command.Parameters.AddWithValue("name", part.Name);
                command.Parameters.AddWithValue("image_file", part.ImageFile);
                command.Parameters.AddWithValue("image_source_url", part.ImageSourceUrl);
                command.Parameters.AddWithValue("spec_source_url", part.SpecSourceUrl);
                command.Parameters.Add(new NpgsqlParameter("specifications", NpgsqlDbType.Jsonb) { Value = specifications });
                await command.ExecuteNonQueryAsync();
            }

            foreach (var offer in report.Data.PriceOffers)
            {
                await using var command = new NpgsqlCommand("""
                    insert into public.price_offers (part_id, store_name, price_php, url, in_stock, updated)
                    values (@part_id, @store_name, @price_php, @url, @in_stock, @updated)
                    on conflict (part_id, store_name) do update set
                        price_php = excluded.price_php,
                        url = excluded.url,
                        in_stock = excluded.in_stock,
                        updated = excluded.updated;
                    """, connection, transaction);
                command.Parameters.AddWithValue("part_id", offer.PartId);
                command.Parameters.AddWithValue("store_name", offer.Store);
                command.Parameters.AddWithValue("price_php", offer.PricePhp);
                command.Parameters.AddWithValue("url", offer.Url);
                command.Parameters.AddWithValue("in_stock", offer.InStock);
                command.Parameters.AddWithValue("updated", offer.Updated);
                await command.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
            Console.WriteLine($"Imported {report.Data.Parts.Count} parts, {report.Data.Stores.Count} stores, and {report.Data.PriceOffers.Count} price offers.");
            Console.WriteLine("Import is an idempotent upsert; it does not delete rows absent from the CSV files.");
            return 0;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static string FindDataDirectory()
    {
        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current is not null)
        {
            var projectData = Path.Combine(current.FullName, "src", "PcBuilder.Web", "Data");
            if (Directory.Exists(projectData))
            {
                return projectData;
            }

            var webProjectData = Path.Combine(current.FullName, "Data");
            if (Path.GetFileName(current.FullName).Equals("PcBuilder.Web", StringComparison.OrdinalIgnoreCase)
                && Directory.Exists(webProjectData))
            {
                return webProjectData;
            }

            current = current.Parent;
        }

        return Path.Combine(Directory.GetCurrentDirectory(), "src", "PcBuilder.Web", "Data");
    }

    private static async Task UpsertCategoriesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        (string Slug, string Name, short Order)[] categories =
        [
            ("cpu", "CPU", 1), ("motherboard", "Motherboard", 2), ("memory", "Memory", 3),
            ("gpu", "GPU", 4), ("storage", "Storage", 5), ("psu", "Power Supply", 6),
            ("case", "Case", 7), ("cooler", "CPU Cooler", 8)
        ];

        foreach (var category in categories)
        {
            await using var command = new NpgsqlCommand("""
                insert into public.categories (slug, name, sort_order)
                values (@slug, @name, @sort_order)
                on conflict (slug) do update set name = excluded.name, sort_order = excluded.sort_order;
                """, connection, transaction);
            command.Parameters.AddWithValue("slug", category.Slug);
            command.Parameters.AddWithValue("name", category.Name);
            command.Parameters.AddWithValue("sort_order", category.Order);
            await command.ExecuteNonQueryAsync();
        }
    }

    private static string CategoryFor(Part part) => part switch
    {
        CpuPart => "cpu",
        MotherboardPart => "motherboard",
        MemoryPart => "memory",
        GpuPart => "gpu",
        StoragePart => "storage",
        PsuPart => "psu",
        CasePart => "case",
        CoolerPart => "cooler",
        _ => throw new InvalidOperationException($"Unsupported part type: {part.GetType().Name}")
    };

    private static string NormalizePostgresUri(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || (!uri.Scheme.Equals("postgres", StringComparison.OrdinalIgnoreCase)
                && !uri.Scheme.Equals("postgresql", StringComparison.OrdinalIgnoreCase)))
        {
            return value;
        }

        var userInfo = uri.GetComponents(UriComponents.UserInfo, UriFormat.UriEscaped);
        var separator = userInfo.IndexOf(':');
        if (separator < 1 || string.IsNullOrWhiteSpace(uri.Host) || string.IsNullOrWhiteSpace(uri.AbsolutePath.Trim('/')))
        {
            throw new InvalidOperationException("The PostgreSQL URI must include username, password, host, and database.");
        }

        return new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/')),
            Username = Uri.UnescapeDataString(userInfo[..separator]),
            Password = Uri.UnescapeDataString(userInfo[(separator + 1)..]),
            SslMode = SslMode.Require,
            GssEncryptionMode = GssEncryptionMode.Disable
        }.ConnectionString;
    }
}
