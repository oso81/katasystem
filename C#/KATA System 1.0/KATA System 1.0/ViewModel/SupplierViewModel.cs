using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Input;
using System;
using System.Collections.Generic;
using System.Text;
using CommunityToolkit.Mvvm.Messaging;
using KATASystem_1_0.ViewModel;

namespace KATASystem_1_0.ViewModel
{
   public class SupplierViewModel: ObservableObject
    {
        
        public ICommand Open_ADDSuppliersCommand { get; }
        public ICommand Open_Supplier_Management_liersCommand { get; }
        public ICommand Open_Purchase_InvoiceCommand { get; }
        public ICommand Open_Procurement_ManagementCommand { get; }

        public ICommand Open_RerchasCommansd {  get; }


        ////////////////////////////////////////////////////////////////

        private object? _CurrentViewModel_supp;
        public object? CurrentViewModel_supp
        {
            get => _CurrentViewModel_supp;
            set => SetProperty(ref _CurrentViewModel_supp, value);

        }
        public SupplierViewModel()
        {
            Open_ADDSuppliersCommand = new RelayCommand(Opensupp);
            Open_Supplier_Management_liersCommand= new RelayCommand(Open_Supplier_Management);
            Open_Purchase_InvoiceCommand = new RelayCommand(Open_Purchase_Invoice);
            Open_RerchasCommansd = new RelayCommand(Open_Rerchas);
            Open_Procurement_ManagementCommand=new RelayCommand(Open_Procurement_Management);

        }
        public void Opensupp()
        {
            CurrentViewModel_supp = new UC_ADD_Supplier_VM();
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag("اضافة مورد"));       
        }
       
      
        public void Open_Supplier_Management()
        {
            CurrentViewModel_supp = new UC_supp_man_VM();
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag("ادارة الموردين"));

        }
        public void supp_man()
        {
            CurrentViewModel_supp = new UC_supp_man_VM();


        }
        public void Open_Purchase_Invoice()
        {
           CurrentViewModel_supp=new UC_Purchase_Invoice_VM();
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag("فاتورة شراء"));

        }
        public void Open_Rerchas()
        {
            CurrentViewModel_supp = new UC_Rerurns_VM();
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag(" مرتجع مشتريات"));


        }
        public void Open_Procurement_Management()
        {
            CurrentViewModel_supp = new UC_Procurement_Management_VM();
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag(" ادارة المشتريات"));
        }


    }
}
