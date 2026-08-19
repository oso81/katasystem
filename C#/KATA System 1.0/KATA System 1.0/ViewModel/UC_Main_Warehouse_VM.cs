using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Input;
using System;
using System.Collections.Generic;
using System.Text;
using CommunityToolkit.Mvvm.Messaging;
using KATASystem_1_0.ViewModel;

namespace KATASystem_1_0.ViewModel
{
    public class UC_Main_Warehouse_VM :ObservableObject
    {
        public ICommand Open_Add_Product_Command { get;  }
        private object? _CurrentViewModel_wh;
        public object? CurrentViewModel_Wh
        {
            get => _CurrentViewModel_wh;
            set => SetProperty(ref _CurrentViewModel_wh, value);

        }

        public UC_Main_Warehouse_VM()
        {
            Open_Add_Product_Command = new RelayCommand(Open_Add_Product);
        }

        public void Open_Add_Product()
        {
            CurrentViewModel_Wh = new UC_Add_Product_VM();
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag("اضافة منتج"));
        }


    }
}
