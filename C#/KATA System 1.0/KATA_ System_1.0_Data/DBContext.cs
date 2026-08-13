using KATASystem_1_0.Coer.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
namespace KATA__System_1._0_Data
{
    public class DBContext:DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlServer(@"Server=.\SQLEXPRESS;Database=kata;Encrypt=False;Integrated Security=True");
        }
        //add Tables
        public DbSet<suppliers> suppliers { get; set; }

    }
}
