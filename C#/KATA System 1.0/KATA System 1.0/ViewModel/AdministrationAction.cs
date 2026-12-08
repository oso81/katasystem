using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Input;

namespace KATASystem_1_0.ViewModel
{
    public class AdministrationAction : ObservableObject
    {
        //اسم الشاشة
        private string _Kay = String.Empty;
        public string Key
        {
            get => _Kay;
            set => SetProperty(ref _Kay, value);
        }
        //نص الزر
        private string _Title = String.Empty;
        public string Title
        {
            get => _Title;
            set => SetProperty(ref _Title, value);
        }
        //الامر عند الضغط على الزر
        private ICommand? _ICommand;
        public ICommand? ICommand
        {
            get => _ICommand;
            set => SetProperty(ref _ICommand, value);
        }
        // حالة الزر
        private bool _IsEnabled = true;
        public bool IsEnabled
        {
            get => _IsEnabled;
            set => SetProperty(ref _IsEnabled, value);
        }
        // رسالة فوق الزر
        private string _ToolTip = String.Empty; 
        public string ToolTip
        {
            get => _ToolTip;
            set => SetProperty( ref _ToolTip, value);
        }
    } 
}
