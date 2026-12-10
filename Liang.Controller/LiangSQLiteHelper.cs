using Liang.IAbstraction;
using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;

namespace Liang.Controller
{
    public class LiangSQLiteHelper : ILiangSQLiteHelper, IDisposable
    {
        private string _connectionString;
        private SqliteConnection _connection;
        public bool SQLiteExist(string dbPath)
        {
            if (string.IsNullOrEmpty(dbPath))
                return false;

            bool result = true;
            _connectionString = @$"Data Source={dbPath};Mode=ReadWriteCreate;Cache=Shared";
            // 确保目录存在
            var directory = Path.GetDirectoryName(dbPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (!string.IsNullOrEmpty(dbPath))
            {
                result = false;
                try
                {
                    var connection = new SqliteConnection(_connectionString);
                    connection.Open(); // 触发异常

                    connection.Close();
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.ToString());
                    throw;
                }
            }

            return result;
        }
        /// <summary>
        /// 创建表
        /// </summary>
        /// <param name="sql">创建表的Sql语句</param>
        public void CreateTable(string sql)
        {
            using (var connection = new SqliteConnection(_connectionString))
            {
                connection.Open();
                using (var command = new SqliteCommand(sql, connection))
                {
                    command.ExecuteNonQuery();
                }
            }
        }

        /// <summary>
        /// 执行非查询Sql语句
        /// </summary>
        /// <param name="sql">Sql语句</param>
        /// <param name="parameters">参数列表</param>
        /// <returns>影响的行数</returns>
        public int ExecuteNonQuery(string sql, params SqliteParameter[] parameters)
        {
            using (var connection = new SqliteConnection(_connectionString))
            {
                connection.Open();
                using (var command = new SqliteCommand(sql, connection))
                {
                    if (parameters != null)
                    {
                        command.Parameters.AddRange(parameters);
                    }
                    return command.ExecuteNonQuery();
                }
            }
        }

        /// <summary>
        /// 执行查询并返回DataTable
        /// </summary>
        /// <param name="sql">Sql查询语句</param>
        /// <param name="parameters">参数列表</param>
        /// <returns>DataTable结果</returns>
        public DataTable ExecuteDataTable(string sql, params SqliteParameter[] parameters)
        {
            using (var connection = new SqliteConnection(_connectionString))
            {
                connection.Open();
                using (var command = new SqliteCommand(sql, connection))
                {
                    if (parameters != null)
                    {
                        command.Parameters.AddRange(parameters);
                    }

                    using (var reader = command.ExecuteReader())
                    {
                        var dataTable = new DataTable();
                        dataTable.Load(reader);
                        return dataTable;
                    }
                }
            }
        }
        /// <summary>
        /// 执行查询并返回第一行第一列的值
        /// </summary>
        /// <param name="sql">Sql查询语句</param>
        /// <param name="parameters">参数列表</param>
        /// <returns>查询结果</returns>
        public object ExecuteScalar(string sql, params SqliteParameter[] parameters)
        {
            using (var connection = new SqliteConnection(_connectionString))
            {
                connection.Open();
                using (var command = new SqliteCommand(sql, connection))
                {
                    if (parameters != null)
                    {
                        command.Parameters.AddRange(parameters);
                    }
                    return command.ExecuteScalar();
                }
            }
        }

        /// <summary>
        /// 执行事务
        /// </summary>
        /// <param name="sqlCommands">Sql命令列表</param>
        /// <returns>是否执行成功</returns>
        public bool ExecuteTransaction(List<SqliteCommand> sqlCommands)
        {
            using (var connection = new SqliteConnection(_connectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        foreach (var cmd in sqlCommands)
                        {
                            cmd.Connection = connection;
                            cmd.Transaction = transaction;
                            cmd.ExecuteNonQuery();
                        }
                        transaction.Commit();
                        return true;
                    }
                    catch
                    {
                        transaction.Rollback();
                        return false;
                    }
                }
            }
        }

        /// <summary>
        /// 批量插入数据
        /// </summary>
        /// <param name="tableName">表名</param>
        /// <param name="dataTable">要插入的数据</param>
        public void BulkInsert(string tableName, DataTable dataTable)
        {
            using (var connection = new SqliteConnection(_connectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        foreach (DataRow row in dataTable.Rows)
                        {
                            var columns = string.Join(", ", dataTable.Columns.Cast<DataColumn>().Select(c => c.ColumnName));
                            var values = string.Join(", ", dataTable.Columns.Cast<DataColumn>().Select(c => $"@{c.ColumnName}"));

                            var sql = $"INSERT INTO {tableName} ({columns}) VALUES ({values})";

                            using (var command = new SqliteCommand(sql, connection, transaction))
                            {
                                foreach (DataColumn column in dataTable.Columns)
                                {
                                    command.Parameters.AddWithValue($"@{column.ColumnName}", row[column]);
                                }
                                command.ExecuteNonQuery();
                            }
                        }
                        transaction.Commit();
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
        }

        /// <summary>
        /// 执行查询并返回强类型列表
        /// </summary>
        public List<T> Query<T>(string sql, Func<IDataReader, T> mapper, params SqliteParameter[] parameters)
        {
            var result = new List<T>();

            using (var connection = new SqliteConnection(_connectionString))
            {
                connection.Open();
                using (var command = new SqliteCommand(sql, connection))
                {
                    if (parameters != null)
                    {
                        command.Parameters.AddRange(parameters);
                    }

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            result.Add(mapper(reader));
                        }
                    }
                }
            }

            return result;
        }

        private bool _disposed = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    if (_connection != null)
                    {
                        _connection.Dispose();
                        _connection = null;
                    }
                }
                _disposed = true;
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }


    }
}
