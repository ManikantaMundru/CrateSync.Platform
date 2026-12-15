using System.Data;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Data.SqlClient;

namespace CrateSync.Platform.Identity.Infrastructure.Security;

/// <summary>
/// Shared, append-only Data Protection key ring. The deployment operator
/// provisions the table before starting either host.
/// </summary>
internal sealed class SqlDataProtectionKeyRepository(string connectionString)
    : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT [Xml]
            FROM [identity].[DataProtectionKeys]
            ORDER BY [Id]
            """;

        using var reader = command.ExecuteReader();
        var elements = new List<XElement>();

        while (reader.Read())
        {
            elements.Add(XElement.Parse(reader.GetString(0)));
        }

        return elements.AsReadOnly();
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        ArgumentNullException.ThrowIfNull(element);

        using var connection = new SqlConnection(connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO [identity].[DataProtectionKeys] ([FriendlyName], [Xml])
            VALUES (@name, @xml)
            """;

        command.Parameters.Add("@name", SqlDbType.NVarChar, 256).Value = friendlyName;
        command.Parameters.Add("@xml", SqlDbType.NVarChar, -1).Value =
            element.ToString(SaveOptions.DisableFormatting);

        command.ExecuteNonQuery();
    }
}
