using Microsoft.Data.SqlClient;

namespace CollabSpace.Util;

public static class DBConnection
{
    private static SqlConnection? _connection;

    public static SqlConnection GetConnection()
    {
        _connection ??= new SqlConnection(PropertyUtil.GetPropertyString());
        if (_connection.State != System.Data.ConnectionState.Open)
            _connection.Open();
        return _connection;
    }

    public static void Close()
    {
        if (_connection is not null)
            _connection.Close();
        _connection = null;
    }
}
