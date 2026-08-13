using KATA__System_1._0_Data;
using KATASystem_1_0.Coer.Models;
using KATASystem_1_0_Data.SQlOperations;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.Linq;
using System.Windows.Input;
namespace KATASystem_1_0.ViewModel
{
  public  class UC_supp_man_VM
    {
        #region Fields
        private IDataHelper<suppliers> _supplierHelper;
        private ObservableCollection<suppliers> _suppliers;
        #endregion

        #region Properties
        public ObservableCollection<suppliers> Suppliers
        {
            get => _suppliers;
            set
            {
                if (_suppliers != value)
                {
                    _suppliers = value;
                    OnPropertyChanged(nameof(Suppliers));
                }
            }
        }
        #endregion
        #region Navigation Fields & Command
        private int _currentIndex = -1;
         
        public ICommand First_Command { get; set; }
        public ICommand Previous_Command { get; set; }
        public ICommand Next_Command { get; set; }
        public ICommand Last_Command { get; set; }
        #endregion
        public UC_supp_man_VM()
        {
            _supplierHelper = new Supplier_Entity();
            Suppliers = new ObservableCollection<suppliers>();

            // تحميل البيانات عند فتح الشاشة
            LoadData();
        }
        private bool Can_Navigate() => Suppliers != null && Suppliers.Count > 0;
      
        public async void LoadData()
        {
            Suppliers.Clear();
            var list = await _supplierHelper.GetAllAsync();
            foreach (var item in list.OrderByDescending(x=>x.Supplier_ID))
            {
                Suppliers.Add(item);
            }
        }

        // PropertyChanged Implementation
        public event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
