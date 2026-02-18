// SplashWindow.xaml.cs
using System;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace UnlockTool
{
    public partial class SplashWindow : Window
    {
        public SplashWindow()
        {
            InitializeComponent();
            Loaded += SplashWindow_Loaded;
        }

        private void SplashWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Анимация появления и "печатания" текста
            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(1.2))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            var scaleX = new DoubleAnimation(0.7, 1, TimeSpan.FromSeconds(1.4))
            {
                EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.8 }
            };

            txtUnlockTool.BeginAnimation(OpacityProperty, fadeIn);
            txtUnlockTool.RenderTransform = new ScaleTransform();
            txtUnlockTool.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
            txtUnlockTool.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, scaleX);

            // Через ~3 секунды переходим к главному окну
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(3200);
                Dispatcher.Invoke(() =>
                {
                    var main = new MainWindow();
                    main.Show();
                    Close();
                });
            });
        }
    }
}