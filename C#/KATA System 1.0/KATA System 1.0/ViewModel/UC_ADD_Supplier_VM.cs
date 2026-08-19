using KATA__System_1._0_Data;
using KATASystem_1_0.Coer.Models;
using KATASystem_1_0_Data.SQlOperations;
using Microsoft.EntityFrameworkCore.Infrastructure.Internal;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace KATASystem_1_0.ViewModel
{
    public class UC_ADD_Supplier_VM : INotifyPropertyChanged
    {
        #region Fields
        private IDataHelper<suppliers> GetHelper_suppliers;
        private suppliers Suppliers;
        private suppliers selectedSuppliers;
        private ObservableCollection<suppliers> ob_suppliers;
        
        #endregion
        #region ICommand
        public ICommand ICommand_Add_Suppliers { get; set; }
        public ICommand ICommand_Edit_Suppliers { get; set; }
        public ICommand ICommand_new_Suppliers { get; set; }
        public ICommand ICommand_delet_Suppliers { get; set; }
        public ICommand ICommand_Frist {  get; set; }
        public ICommand ICommand_Previous {  get; set; }
        public ICommand ICommand_Next {  get; set; }
        public ICommand ICommand_Last {  get; set; }
        #endregion

        public suppliers SelectedSuppliers
        {
            get
            {
                return selectedSuppliers;
            }

            set
            {
                if (selectedSuppliers != value)
                {
                    selectedSuppliers = value;
                    OnPropertyChanged(nameof(SelectedSuppliers));
                }
            }
        }
        public ObservableCollection<suppliers> Ob_suppliers
        {
            get
            {
                return ob_suppliers;
            }

            set
            {
                if (ob_suppliers != value)
                {
                    ob_suppliers = value;
                    OnPropertyChanged(nameof(Ob_suppliers));
                }
            }
        }
        //تغير حالة ازرار الشاشة
        #region new mode
        private bool _IsNewMode;
        public bool isNewMode
        {
            get => _IsNewMode;
            set
            {
                if(_IsNewMode != value)
                {
                    _IsNewMode= value;
                    OnPropertyChanged(nameof(_IsNewMode));
                    OnPropertyChanged(nameof(CanSave));
                    OnPropertyChanged(nameof(ConEdit));
                    OnPropertyChanged(nameof(ConDelet));
                    OnPropertyChanged(nameof(ConBorder));

                }
            }
        }
        public bool CanSave => _IsNewMode;
        public bool ConEdit => _IsNewMode;
        public bool ConDelet => _IsNewMode;
        public bool ConBorder => _IsNewMode;
        #endregion
        public UC_ADD_Supplier_VM()
        {
            Suppliers = new suppliers();
            ob_suppliers = new ObservableCollection<suppliers>();
            GetHelper_suppliers = new Supplier_Entity();

            //Load data 
            LoadData();
            isNewMode = false;
            //ADD
            ICommand_Add_Suppliers =new RelayCommand(Add_Suppliers);
            //Edit
            ICommand_Edit_Suppliers = new RelayCommand(Edit_Suppliers);
            //new
            ICommand_new_Suppliers = new RelayCommand(new_Suppliers);
            //delet
            ICommand_delet_Suppliers=new RelayCommand(delet_Suppliers);
            //<< |< >| >>
            ICommand_Frist=new RelayCommand(First_Supplier);
            ICommand_Previous=new RelayCommand(Previous_Supplier);
            ICommand_Next=new RelayCommand(Next_Supplier);
            ICommand_Last = new RelayCommand(Last_Supplier);
        }

        public int _currentIndex = 0;
        private async void new_Suppliers()
        {
            SelectedSuppliers=new suppliers();
            isNewMode = true;

        }
        private async void Edit_Suppliers()
        {
            if (Suppliers != null)
            {
                await GetHelper_suppliers.EditAsync(SelectedSuppliers);
                MessageBox.Show($"  تم تعديل المورد \n {SelectedSuppliers.Supplier_Name} : اسم المورد ", "تنبية", MessageBoxButton.OK, MessageBoxImage.Warning);

                LoadData();
           

            }
        }
        private async void Add_Suppliers()
        {
           


            
            var sup = await GetHelper_suppliers.GetAllAsync();
            bool exists = sup.Any(x => string.Equals(x.Supplier_Name?.Trim(),
                SelectedSuppliers.Supplier_Name.Trim(),
                StringComparison.OrdinalIgnoreCase));


            if (exists)
            {
                MessageBox.Show($"  المورد مسجل في النظام \n {SelectedSuppliers.Supplier_ID} : معرف المورد ", "تنبية", MessageBoxButton.OK, MessageBoxImage.Warning);
                return ;
            }
            await GetHelper_suppliers.AddAsync(SelectedSuppliers);
            MessageBox.Show("تم اضافة المورد", "تنبية", MessageBoxButton.OK, MessageBoxImage.Information);

            LoadData();

        }
        private async void delet_Suppliers()
        {
            if (Suppliers != null)
            {
                await GetHelper_suppliers.RemoveAsync(SelectedSuppliers.Supplier_ID);
                MessageBox.Show($"  تم حذف المورد \n {SelectedSuppliers.Supplier_Name} : اسم المورد ", "تنبية", MessageBoxButton.OK, MessageBoxImage.Warning);

                LoadData();


            }
        }
        private async void LoadData()
        {
            ob_suppliers.Clear();
            var list= await GetHelper_suppliers.GetAllAsync();
            foreach (suppliers suppliers in list.OrderByDescending(x=>x.Supplier_ID))
            {
                ob_suppliers.Add(suppliers);

            }
            if(ob_suppliers.Count > 0)
            {
                SelectedSuppliers = ob_suppliers[0];
            }
        }

        private void First_Supplier()
        {
            if (ob_suppliers.Count == 0)
                return;

            _currentIndex = 0;
            SelectedSuppliers = ob_suppliers[_currentIndex];
        }

        private void Previous_Supplier()
        {
            if (_currentIndex > 0)
            {
                _currentIndex--;
                SelectedSuppliers = ob_suppliers[_currentIndex];
            }
        }

        private void Next_Supplier()
        {
            if (_currentIndex < ob_suppliers.Count - 1)
            {
                _currentIndex++;
                SelectedSuppliers = ob_suppliers[_currentIndex];
            }
        }

        private void Last_Supplier()
        {
            if (ob_suppliers.Count == 0)
                return;

            _currentIndex = ob_suppliers.Count - 1;
            SelectedSuppliers = ob_suppliers[_currentIndex];
        }

        //PropertyChanged
        public event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged(string PropertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(PropertyName));
        }


    }
}
