using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Input;
using System;
using System.Collections.Generic;
using System.Text;
using CommunityToolkit.Mvvm.Messaging;
using KATA_System_1_0.ViewModel;

namespace KATASystem_1_0.ViewModel
{
   public class SupplierViewModel: ObservableObject
    {
        
        public ICommand Open_ADDSuppliersCommand { get; }

        private object? _CurrentViewModel_supp;
        public object? CurrentViewModel_supp
        {
            get => _CurrentViewModel_supp;
            set => SetProperty(ref _CurrentViewModel_supp, value);

        }
        public SupplierViewModel()
        {
            Open_ADDSuppliersCommand = new RelayCommand(Opensupp);

        }
        public void Opensupp()
        {
            CurrentViewModel_supp = new UC_ADD_Supplier_VM();
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag("اضافة مورد"));
        }


    }
}
