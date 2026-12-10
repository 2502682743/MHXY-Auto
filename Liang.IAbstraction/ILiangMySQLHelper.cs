using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Data;

namespace Liang.IAbstraction
{
    public interface ILiangMySQLHelper : IDisposable
    {
        /// <summary>
        /// 检查MySQL数据库连接是否可用
        /// </summary>
        /// <param name="connectionString">MySQL连接字符串</param>
        /// <returns>是否连接成功</returns>
        bool MySQLConnectionTest(string connectionString);

        /// <summary>
        /// 创建表
        /// </summary>
        /// <param name="sql">创建表的SQL语句</param>
        void CreateTable(string sql);

        /// <summary>
        /// 执行非查询SQL语句
        /// </summary>
        /// <param name="sql">SQL语句</param>
        /// <param name="parameters">参数列表</param>
        /// <returns>影响的行数</returns>
        int ExecuteNonQuery(string sql, params MySqlParameter[] parameters);

        /// <summary>
        /// 执行查询并返回DataTable
        /// </summary>
        /// <param name="sql">SQL查询语句</param>
        /// <param name="parameters">参数列表</param>
        /// <returns>DataTable结果</returns>
        DataTable ExecuteDataTable(string sql, params MySqlParameter[] parameters);

        /// <summary>
        /// 执行查询并返回第一行第一列的值
        /// </summary>
        /// <param name="sql">SQL查询语句</param>
        /// <param name="parameters">参数列表</param>
        /// <returns>查询结果</returns>
        object ExecuteScalar(string sql, params MySqlParameter[] parameters);

        /// <summary>
        /// 执行事务
        /// </summary>
        /// <param name="sqlCommands">SQL命令列表</param>
        /// <returns>是否执行成功</returns>
        bool ExecuteTransaction(List<MySqlCommand> sqlCommands);

        /// <summary>
        /// 批量插入数据
        /// </summary>
        /// <param name="tableName">表名</param>
        /// <param name="dataTable">要插入的数据</param>
        void BulkInsert(string tableName, DataTable dataTable);

        /// <summary>
        /// 执行查询并返回强类型列表
        /// </summary>
        /// <typeparam name="T">返回类型</typeparam>
        /// <param name="sql">SQL查询语句</param>
        /// <param name="mapper">数据映射函数</param>
        /// <param name="parameters">参数列表</param>
        /// <returns>强类型列表</returns>
        List<T> Query<T>(string sql, Func<IDataReader, T> mapper, params MySqlParameter[] parameters);
    }
}