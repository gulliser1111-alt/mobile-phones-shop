using Microsoft.Data.Sqlite;

namespace MobilePhones.App.Data;

/// <summary>Небольшие помощники для работы с SQLite.</summary>
public static class Db
{
    public static SqliteCommand Cmd(SqliteConnection conn, string sql,
                                    SqliteTransaction? tx = null,
                                    params object?[] parameters)
    {
        // Microsoft.Data.Sqlite требует именованные параметры:
        // заменяем позиционные «?» на @p0, @p1, ...
        var text = new System.Text.StringBuilder();
        var index = 0;
        foreach (var ch in sql)
            text.Append(ch == '?' ? $"@p{index++}" : ch);
        var cmd = conn.CreateCommand();
        cmd.CommandText = text.ToString();
        if (tx is not null) cmd.Transaction = tx;
        for (var i = 0; i < parameters.Length; i++)
            cmd.Parameters.AddWithValue($"@p{i}", parameters[i] ?? DBNull.Value);
        return cmd;
    }

    public static int Exec(SqliteConnection conn, string sql,
                           SqliteTransaction? tx = null,
                           params object?[] parameters)
        => Cmd(conn, sql, tx, parameters).ExecuteNonQuery();

    public static object? Scalar(SqliteConnection conn, string sql,
                                 SqliteTransaction? tx = null,
                                 params object?[] parameters)
        => Cmd(conn, sql, tx, parameters).ExecuteScalar();

    public static long Long(SqliteConnection conn, string sql,
                            SqliteTransaction? tx = null,
                            params object?[] parameters)
        => Convert.ToInt64(Scalar(conn, sql, tx, parameters));

    public static List<T> Query<T>(SqliteConnection conn, string sql,
                                   Func<SqliteDataReader, T> map,
                                   params object?[] parameters)
    {
        using var reader = Cmd(conn, sql, null, parameters).ExecuteReader();
        var result = new List<T>();
        while (reader.Read()) result.Add(map(reader));
        return result;
    }

    public static T? QueryOne<T>(SqliteConnection conn, string sql,
                                 Func<SqliteDataReader, T> map,
                                 params object?[] parameters) where T : class
    {
        using var reader = Cmd(conn, sql, null, parameters).ExecuteReader();
        return reader.Read() ? map(reader) : null;
    }
}
