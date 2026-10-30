using Prism.Mvvm;
using System;

namespace Lyrixound.ViewModels
{
    public class LyricLineViewModel : BindableBase
    {
        private bool _isActive;
        private string _translation;

        public TimeSpan Timestamp { get; set; }
        public string Text { get; set; }

        public string Translation
        {
            get => _translation;
            set
            {
                if (SetProperty(ref _translation, value))
                    RaisePropertyChanged(nameof(HasTranslation));
            }
        }

        public bool HasTranslation => !string.IsNullOrWhiteSpace(_translation);

        public bool IsActive
        {
            get => _isActive;
            set => SetProperty(ref _isActive, value);
        }

        public LyricLineViewModel(TimeSpan timestamp, string text)
        {
            Timestamp = timestamp;
            Text = text;
        }
    }
}
