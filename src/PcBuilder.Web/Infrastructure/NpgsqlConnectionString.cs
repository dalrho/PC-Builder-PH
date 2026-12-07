using Npgsql;

namespace PcBuilder.Web.Infrastructure;

public static class NpgsqlConnectionString
{
    public static string Normalize(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || (!uri.Scheme.Equals("postgres", StringComparison.OrdinalIgnoreCase)
                && !uri.Scheme.Equals("postgresql", StringComparison.OrdinalIgnoreCase)))
        {
            return new NpgsqlConnectionStringBuilder(value)
            {
                GssEncryptionMode = GssEncryptionMode.Disable
            }.ConnectionString;
        }

        var escapedUserInfo = uri.GetComponents(UriComponents.UserInfo, UriFormat.UriEscaped);
        var passwordSeparator = escapedUserInfo.IndexOf(':');
        if (passwordSeparator < 1)
        {
            throw new InvalidOperationException("The Supabase PostgreSQL URI must include a username and password.");
        }

        var database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
        if (string.IsNullOrWhiteSpace(uri.Host) || string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException("The Supabase PostgreSQL URI must include a host and database name.");
        }

        var connectionString = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = database,
            Username = Uri.UnescapeDataString(escapedUserInfo[..passwordSeparator]),
            Password = Uri.UnescapeDataString(escapedUserInfo[(passwordSeparator + 1)..]),
            SslMode = SslMode.Require,
            GssEncryptionMode = GssEncryptionMode.Disable
        };

        return connectionString.ConnectionString;
    }
}
