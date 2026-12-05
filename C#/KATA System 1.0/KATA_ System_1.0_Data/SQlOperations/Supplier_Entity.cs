using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace KATASystem_1_0_Data.SQlOperations
{
    public class Supplier_Entity : IDataHelper<Supplier>
    {
        private DBContext db;
        public Supplier_Entity()
        {
            db = new DBContext();
        }
        public async Task AddAsync(Supplier table)
        {
            await db.Suppliers.AddAsync(table);
            await db.SaveChangesAsync();
        }

        public async Task EditAsync(Supplier table)
        {
            db.Suppliers.Update(table);
            await db.SaveChangesAsync();

        }

        public async Task<Supplier> FindAsync(int Id)
        {
            return await db.Suppliers.FindAsync(Id);
        }

        public async Task<List<Supplier>> GetAllAsync()
        {
            return await db.Suppliers.ToListAsync();
        }

        public async Task RemoveAsync(int id)
        {
            var iteam=await db.Suppliers.FindAsync(id);
            db.Suppliers.Remove(iteam);
            await db.SaveChangesAsync();
        }

        public async Task<List<Supplier>> SearchAsync(string Iteam)
        {
            return await db.Suppliers
                .Where(x => x.Id.ToString() == Iteam 
                ||  x.Name.Contains(Iteam)
                ||  x.Phone.Contains(Iteam)
                ||  x.Mobile.Contains(Iteam)
            ).ToListAsync();
        }
    }
}
