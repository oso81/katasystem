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
       
        //PropertyChanged
        public event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged(string PropertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(PropertyName));
        }


    }
}
