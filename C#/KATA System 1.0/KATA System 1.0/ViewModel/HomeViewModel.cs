using System;
using System.Collections.Generic;
using System.Data.Odbc;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
namespace KATASystem_1_0.ViewModel
{
    public class HomeViewModel:ObservableObject
    {
       private MainViewModel mainViewModel;
        public HomeViewModel(MainViewModel mainViewModel)
        {
            this.mainViewModel = mainViewModel;
        }
        public void opun_hom()
        {
            mainViewModel.CurrentViewModel=new HomeViewModel(mainViewModel);
            mainViewModel.Title = "لوحة التكم";
        }
    }
}
