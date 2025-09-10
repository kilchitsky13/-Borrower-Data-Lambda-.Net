using Amazon.Lambda.Core;
using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using Oracle.ManagedDataAccess.Client;
using System.Data;
using System.Text.Json;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace BorrowerData.Lambda;

public class Function
{
    private readonly IAmazonSecretsManager _secrets = new AmazonSecretsManagerClient();

    public async Task<string> FunctionHandler(ILambdaContext ctx)
    {
        ctx.Logger.LogLine("Risk job Lambda started.");

        // 1) Get DB credentials from Secrets Manager
        var secretId = Environment.GetEnvironmentVariable("DB_SECRET_ID"); // e.g. "rds/oracle/borrowerapp"
        var secret = await _secrets.GetSecretValueAsync(new GetSecretValueRequest { SecretId = secretId });
        var db = JsonSerializer.Deserialize<DbSecret>(secret.SecretString!);

        // 2) Build an SSL/TLS-enabled connection string (example with TCPS)
        // For strict SSL, you’ll configure TCPS and wallet/certs per your org policy.
        // Simplified example showing common properties:
        string connStr =
            $"User Id={db.username};Password={db.password};" +
            // Replace HOST, PORT, SERVICE_NAME with your RDS values
            "Data Source=(DESCRIPTION=(ADDRESS=(PROTOCOL=TCPS)(HOST=" + db.host + ")(PORT=" + db.port + "))" +
            "(CONNECT_DATA=(SERVICE_NAME=" + db.dbname + ")));Pooling=true;Validate Connection=true;";

        using var conn = new OracleConnection(connStr);
        await conn.OpenAsync();

        ctx.Logger.LogLine("Connected to Oracle.");

        // 3) Mock “pull borrower data” - you can replace with real SQL
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT 'Alice Johnson' AS NAME, 720 AS CREDIT_SCORE FROM DUAL
                            UNION ALL SELECT 'Bob Smith', 650 FROM DUAL
                            UNION ALL SELECT 'Charlie Davis', 580 FROM DUAL";

        using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.CloseConnection);
        int count = 0;
        while (await reader.ReadAsync())
        {
            count++;
            ctx.Logger.LogLine($"Borrower: {reader.GetString(0)}, Score: {reader.GetInt32(1)}");
        }

        ctx.Logger.LogLine($"Pulled {count} borrower records.");
        ctx.Logger.LogLine("Risk job Lambda finished.");
        return $"OK: {count}";
    }

    private record DbSecret(string username, string password, string host, int port, string dbname);
}
