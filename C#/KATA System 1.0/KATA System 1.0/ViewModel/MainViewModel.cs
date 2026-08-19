using Azure.Identity;
using System;
using System.Collections.Generic;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Input;
using KATASystem_1_0.ViewModel;
using CommunityToolkit.Mvvm.Messaging;

namespace KATASystem_1_0.ViewModel
{
   public  class MainViewModel : ObservableObject
    {
        private string? _Title;
        public ICommand OpenSuppliersCommand { get; }
        public ICommand OpenWarhouseCommand { get; }
        public ICommand OpenSaleCommand { get; }
        public ICommand OpenHomeCommand { get; }
        public string? Title
        {
            get => _Title;
            set => SetProperty(ref _Title, value);
        }
        private object? _CurrentViewModel;

        public object? CurrentViewModel
        {
            get => _CurrentViewModel;
            set=>SetProperty(ref _CurrentViewModel, value);
        }
        //اول صفحة تضهر
     

        public MainViewModel()
        {
            OpenHome();
            OpenSuppliersCommand = new RelayCommand(OpenSupp);
            OpenHomeCommand = new RelayCommand(OpenHome);
            OpenWarhouseCommand = new RelayCommand(OpenWH);
            OpenSaleCommand = new RelayCommand(OpenSale);
            WeakReferenceMessenger.Default.Register<ChangeTitleMessag>(this, (r, m) => { Title = m.Title; });
        }
      
        public void OpenSupp()
        {
            CurrentViewModel = new SupplierViewModel();
            Title = "ادارة المشتريات";

        }
        public void OpenSale()
        {
            CurrentViewModel = new UC_Main_Sales_VM();
            Title = "ادارة المبيعات";

        }
        public void OpenWH()
        {
            CurrentViewModel = new UC_Main_Warehouse_VM();
            Title = " المخزن";

        }

        public void OpenHome()
        {
            CurrentViewModel = new HomeViewModel(this);
            Title = "لوحة التحكم";
        }

        public void SetTitle(string title)
        {
            Title = title;
        }




    }
       

    
}
