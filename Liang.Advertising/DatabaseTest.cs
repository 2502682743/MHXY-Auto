using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Liang.Advertising
{
    public class TestDbContext : DbContext
    {
        public TestDbContext(DbContextOptions<TestDbContext> options) : base(options)
        {
        }

        public DbSet<TestAdvertisement> Advertisements { get; set; }
    }

    public class TestAdvertisement
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Url { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class DatabaseTest
    {
        public static void RunTest(string connectionString)
        {
            try
            {
                var options = new DbContextOptionsBuilder<TestDbContext>()
                    .UseMySql(connectionString, ServerVersion.AutoDetect(connectionString))
                    .Options;

                using (var db = new TestDbContext(options))
                {
                    // 确保数据库已创建
                    db.Database.EnsureCreated();
                    Console.WriteLine("数据库创建成功");

                    // 添加测试数据
                    if (!db.Advertisements.Any())
                    {
                        db.Advertisements.Add(new TestAdvertisement
                        {
                            Title = "测试广告1",
                            Url = "https://www.example.com/1",
                            CreatedAt = DateTime.Now
                        });
                        db.Advertisements.Add(new TestAdvertisement
                        {
                            Title = "测试广告2",
                            Url = "https://www.example.com/2",
                            CreatedAt = DateTime.Now
                        });
                        db.SaveChanges();
                        Console.WriteLine("测试数据添加成功");
                    }

                    // 查询数据
                    var advertisements = db.Advertisements.ToList();
                    Console.WriteLine($"查询到 {advertisements.Count} 条广告数据");
                    foreach (var ad in advertisements)
                    {
                        Console.WriteLine($"ID: {ad.Id}, Title: {ad.Title}, Url: {ad.Url}");
                    }
                }

                Console.WriteLine("数据库连接测试成功");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"数据库连接测试失败: {ex.Message}");
            }
        }
    }
}
