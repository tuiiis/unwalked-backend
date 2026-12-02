using Npgsql;

namespace Unwalked.Infrastructure.Persistence;

internal static class CategoryIds
{
    public static async Task<Dictionary<string, int>> LoadAsync(NpgsqlConnection connection, string[] codes, CancellationToken cancellationToken)
    {
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        await using var select = new NpgsqlCommand("SELECT code, id FROM category WHERE code = ANY(@codes)", connection);
        select.Parameters.AddWithValue("codes", codes);
        await using var reader = await select.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            ids[reader.GetString(0)] = reader.GetInt32(1);
        }

        return ids;
    }
}
