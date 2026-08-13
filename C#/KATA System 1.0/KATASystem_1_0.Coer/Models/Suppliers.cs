using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace KATASystem_1_0.Coer.Models
{
    public class suppliers
    {

        [Key] public int Supplier_ID { get; set; }
        public string Supplier_Name { get; set; }
        public string  Phone { get; set; }
        public string  Mobile { get; set; }    
        public string Addresd { get; set; }
        public string Notes { get; set; }
       
    }
}
