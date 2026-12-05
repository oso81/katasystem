using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace KATASystem_1_0.Core.Models
{
    // ===== الدفعة 4: الأطراف (الموردين والعملاء) =====

    /// <summary>
    /// جدول الموردين. الاسم في الكود Supplier، والجدول والأعمدة في قاعدة البيانات بقيت بأسمائها القديمة (suppliers, Supplier_ID, Supplier_Name, Addresd) عبر الـ Fluent API في DBContext.B4.cs.
    /// أضيف له: حساب المورد، الحد الائتماني، نشط، تاريخ الإنشاء.
    /// </summary>
    public class Supplier
    {
        [Key] public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Mobile { get; set; } = string.Empty;
        [Column("Addresd")] // اسم العمود الحالي في قاعدة البيانات، لا يتغير
        public string Address { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;

        public int? AccountId { get; set; }
        public Account? Account { get; set; }
        public decimal CreditLimit { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    public class Customer
    {
        public int Id { get; set; }
        [MaxLength(200)] public string Name { get; set; } = string.Empty;
        [MaxLength(30)] public string Phone { get; set; } = string.Empty;
        [MaxLength(30)] public string? Mobile { get; set; }
        [MaxLength(300)] public string Address { get; set; } = string.Empty;
        public int? AccountId { get; set; }          // حساب العميل في دليل الحسابات
        public Account? Account { get; set; }
        public decimal CreditLimit { get; set; }     // الحد الائتماني
        public string? Notes { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
