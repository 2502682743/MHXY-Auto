using Liang.Model;
using Microsoft.EntityFrameworkCore;
using System;
using TaskStatus = Liang.Model.TaskStatus;


namespace Liang.Advertising.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        public DbSet<Advertisement> Advertisements { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Client> Clients { get; set; }
        public DbSet<ClientStatus> ClientStatuses { get; set; }
        public DbSet<TaskStatus> TaskStatuses { get; set; }
        public DbSet<TaskStatusHeadPic> TaskStatusHeadPics { get; set; }
        public DbSet<ClientCcreenshot> ClientScreenshots { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // 配置User表
            modelBuilder.Entity<User>()
                .ToTable("Users")
                .HasKey(u => u.Id);
            modelBuilder.Entity<User>()
                .Property(u => u.Id)
                .ValueGeneratedOnAdd();
            modelBuilder.Entity<User>()
                .Property(u => u.Email)
                .IsRequired()
                .HasMaxLength(100);
            modelBuilder.Entity<User>()
                .Property(u => u.CreatedAt)
                .HasDefaultValue(DateTime.Now);
            modelBuilder.Entity<User>()
                .Property(u => u.UpdatedAt)
                .HasDefaultValue(DateTime.Now);

            // 配置Client表
            modelBuilder.Entity<Client>()
                .ToTable("Clients")
                .HasKey(c => c.Id);
            modelBuilder.Entity<Client>()
                .Property(c => c.Id)
                .ValueGeneratedOnAdd();
            modelBuilder.Entity<Client>()
                .Property(c => c.UserId)
                .IsRequired();
            modelBuilder.Entity<Client>()
                .Property(c => c.ClientName)
                .HasMaxLength(50);
            modelBuilder.Entity<Client>()
                .Property(c => c.ClientId)
                .IsRequired()
                .HasMaxLength(50);
            modelBuilder.Entity<Client>()
                .Property(c => c.IsActive)
                .HasDefaultValue(true);
            modelBuilder.Entity<Client>()
                .Property(c => c.CreatedAt)
                .HasDefaultValue(DateTime.Now);
            modelBuilder.Entity<Client>()
                .Property(c => c.UpdatedAt)
                .HasDefaultValue(DateTime.Now);

            // 配置User与Client的关系
            modelBuilder.Entity<Client>()
                .HasOne(c => c.User)
                .WithMany(u => u.Clients)
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // 配置ClientStatus表
            modelBuilder.Entity<ClientStatus>()
                .ToTable("ClientStatus")
                .HasKey(cs => cs.Id);
            modelBuilder.Entity<ClientStatus>()
                .Property(cs => cs.Id)
                .ValueGeneratedOnAdd();
            modelBuilder.Entity<ClientStatus>()
                .Property(cs => cs.ClientId)
                .IsRequired();
            modelBuilder.Entity<ClientStatus>()
                .Property(cs => cs.GameRegion)
                .HasMaxLength(100);
            modelBuilder.Entity<ClientStatus>()
                .Property(cs => cs.IsLuxuryClothing)
                .HasDefaultValue(false);
            modelBuilder.Entity<ClientStatus>()
                .Property(cs => cs.CurrentTask)
                .HasMaxLength(200);
            modelBuilder.Entity<ClientStatus>()
                .Property(cs => cs.Status)
                .HasDefaultValue(0);
            modelBuilder.Entity<ClientStatus>()
                .Property(cs => cs.Screenshot)
                .HasColumnType("text");
            modelBuilder.Entity<ClientStatus>()
                .Property(cs => cs.UploadedAt)
                .IsRequired()
                .HasDefaultValue(DateTime.Now);
            modelBuilder.Entity<ClientStatus>()
                .Property(cs => cs.CreatedAt)
                .HasDefaultValue(DateTime.Now);

            // 配置Client与ClientStatus的关系
            modelBuilder.Entity<ClientStatus>()
                .HasOne(cs => cs.Client)
                .WithMany(c => c.ClientStatuses)
                .HasForeignKey(cs => cs.ClientId)
                .OnDelete(DeleteBehavior.Cascade);

            // 为ClientStatus添加索引
            modelBuilder.Entity<ClientStatus>()
                .HasIndex(cs => new { cs.ClientId, cs.UploadedAt })
                .IsDescending(false, true);

            // 配置TaskStatus表
            modelBuilder.Entity<TaskStatus>()
                .ToTable("TaskStatus")
                .HasKey(ts => ts.Id);
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.Id)
                .ValueGeneratedOnAdd();
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.ClientId)
                .IsRequired();
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.Status);
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.Repair);
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.Name)
                .HasMaxLength(255);
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.Title)
                .HasMaxLength(255);
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.Iscaptain);
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.IssetheadPic);
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.HYZ);
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.GoldCoin);
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.SilverCoin);
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.HeadPic)
                .HasColumnType("blob")
                .IsRequired(false);
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.CreatedAt)
                .IsRequired();
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.UpdatedAt)
                .IsRequired();
            modelBuilder.Entity<TaskStatus>()
                .Property(ts => ts.Handle)
                .IsRequired()
                .HasConversion(
                    v => v.ToInt64(),
                    v => new IntPtr(v)
                );


            // 配置Client与TaskStatus的关系
            modelBuilder.Entity<TaskStatus>()
                .HasOne(ts => ts.Client)
                .WithMany(c => c.TaskStatuses)
                .HasForeignKey(ts => ts.ClientId)
                .OnDelete(DeleteBehavior.Cascade);

            // 为TaskStatus添加索引
            modelBuilder.Entity<TaskStatus>()
                .HasIndex(ts => new { ts.ClientId, ts.Name });
            // 为Handle字段添加索引
            modelBuilder.Entity<TaskStatus>()
                .HasIndex(ts => ts.Handle);

            // 配置TaskStatusHeadPic表
            modelBuilder.Entity<TaskStatusHeadPic>()
                .ToTable("TaskStatusHeadPic")
                .HasKey(tshp => tshp.Id);
            modelBuilder.Entity<TaskStatusHeadPic>()
                .Property(tshp => tshp.Id)
                .ValueGeneratedOnAdd();
            modelBuilder.Entity<TaskStatusHeadPic>()
                .Property(tshp => tshp.TaskStatusId)
                .IsRequired();
            modelBuilder.Entity<TaskStatusHeadPic>()
                .Property(tshp => tshp.HeadPic)
                .HasColumnType("blob")
                .IsRequired(false);
            modelBuilder.Entity<TaskStatusHeadPic>()
                .Property(tshp => tshp.CreatedAt)
                .IsRequired()
                .HasDefaultValue(DateTime.Now);
            modelBuilder.Entity<TaskStatusHeadPic>()
                .Property(tshp => tshp.UpdatedAt)
                .IsRequired()
                .HasDefaultValue(DateTime.Now);

            // 配置TaskStatus与TaskStatusHeadPic的关系
            modelBuilder.Entity<TaskStatusHeadPic>()
                .HasOne(tshp => tshp.TaskStatus)
                .WithOne(ts => ts.TaskStatusHeadPic)
                .HasForeignKey<TaskStatusHeadPic>(tshp => tshp.TaskStatusId)
                .OnDelete(DeleteBehavior.Cascade);

            // 为TaskStatusHeadPic添加索引
            modelBuilder.Entity<TaskStatusHeadPic>()
                .HasIndex(tshp => tshp.TaskStatusId);

            // 配置ClientCcreenshot表
            modelBuilder.Entity<ClientCcreenshot>()
                .ToTable("ClientCcreenshot")
                .HasKey(cs => cs.Id);
            modelBuilder.Entity<ClientCcreenshot>()
                .Property(cs => cs.Id)
                .ValueGeneratedOnAdd();
            modelBuilder.Entity<ClientCcreenshot>()
                .Property(cs => cs.ClientId)
                .IsRequired();
            modelBuilder.Entity<ClientCcreenshot>()
                .Property(cs => cs.Screenshot)
                .HasColumnType("longblob")
                .IsRequired(false);
            modelBuilder.Entity<ClientCcreenshot>()
                .Property(cs => cs.CreatedAt)
                .IsRequired()
                .HasDefaultValue(DateTime.Now);
            modelBuilder.Entity<ClientCcreenshot>()
                .Property(cs => cs.UpdatedAt)
                .IsRequired()
                .HasDefaultValue(DateTime.Now);

            // 配置Client与ClientCcreenshot的关系
            modelBuilder.Entity<ClientCcreenshot>()
                .HasOne(cs => cs.Client)
                .WithMany(c => c.ClientScreenshots)
                .HasForeignKey(cs => cs.ClientId)
                .OnDelete(DeleteBehavior.Cascade);

            // 为ClientCcreenshot添加索引
            modelBuilder.Entity<ClientCcreenshot>()
                .HasIndex(cs => cs.ClientId);
        }
    }
}
