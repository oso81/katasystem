using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Text;
using System.Windows.Input;

namespace KATASystem_1_0.ViewModel
{
   public class RelayCommand:ICommand
    {
        private readonly Action _execute;
        public RelayCommand(Action execute)
        {
            _execute = execute;
        }
        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter)=> true;
        public void Execute(object? parameter)
        {
            _execute();
        }
    }
}
