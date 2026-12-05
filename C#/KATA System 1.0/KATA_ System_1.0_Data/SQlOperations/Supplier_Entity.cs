using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace KATASystem_1_0_Data.SQlOperations
{
    public class Supplier_Entity : IDataHelper<suppliers>
    {
        private DBContext db;
        public Supplier_Entity()
        {
            db = new DBContext();
        }
        public async Task AddAsync(suppliers table)
        {
            await db.suppliers.AddAsync(table);
            await db.SaveChangesAsync();
        }

        public async Task EditAsync(suppliers table)
        {
            db.suppliers.Update(table);
            await db.SaveChangesAsync();

        }

        public async Task<suppliers> FindAsync(int Id)
        {
            return await db.suppliers.FindAsync(Id);
        }

        public async Task<List<suppliers>> GetAllAsync()
        {
            return await db.suppliers.ToListAsync();
        }

        public async Task RemoveAsync(int id)
        {
            var iteam=await db.suppliers.FindAsync(id);
            db.suppliers.Remove(iteam);
            await db.SaveChangesAsync();
        }

        public async Task<List<suppliers>> SearchAsync(string Iteam)
        {
            return await db.suppliers
                .Where(x => x.Supplier_ID.ToString() == Iteam 
                ||  x.Supplier_Name.Contains(Iteam)
                ||  x.Phone.Contains(Iteam)
                ||  x.Mobile.Contains(Iteam)
            ).ToListAsync();
        }
    }
}
