using System;
using System.Collections.Generic;
using System.Text;

namespace KATASystem_1_0.ViewModel
{
    public class ChangeTitleMessag
    {
        public string Title { get; }
        public object? Source { get; init; }
        public ChangeTitleMessag(string title) {  Title = title; }
    }
}
