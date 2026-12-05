using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace KATASystem_1_0.Core.Models
{
    public class suppliers
    {

        [Key] public int Supplier_ID { get; set; }
        public string Supplier_Name { get; set; }
        public string  Phone { get; set; }
        public string  Mobile { get; set; }    
        [Column("Addresd")] // اسم العمود الحالي في قاعدة البيانات، لا يتغير
        public string Address { get; set; }
        public string Notes { get; set; }
       
    }
}
