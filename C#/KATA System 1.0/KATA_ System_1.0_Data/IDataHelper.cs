using System;
using System.Collections.Generic;
using System.Text;

namespace KATA__System_1._0_Data
{
    public interface IDataHelper<Table>
    {
        // Read
        Task<List<Table>> GetAllAsync();
        Task<List<Table>> SearchAsync(string Iteam);
        Task<Table> FindAsync(int Id);
        // Write
        Task AddAsync(Table table);
        Task EditAsync(Table table);
        Task RemoveAsync(int id);

    }
}
