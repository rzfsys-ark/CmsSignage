Imports System
Imports System.Windows

' Explicit entry point. App.xaml deliberately has no x:Class, so the VB
' markup generator produces no App partial class (its generated part
' declared IComponentConnector without InitializeComponent in the same
' part — BC30149, unfixable from user code). The theme is merged here.
Module Program

    <STAThread()>
    Sub Main()
        Dim app As New Application()
        app.Resources.MergedDictionaries.Add(
            New ResourceDictionary With {
                .Source = New Uri("pack://application:,,,/CmsSignage.Receiver;component/Theme.xaml", UriKind.RelativeOrAbsolute)})
        app.ShutdownMode = ShutdownMode.OnMainWindowClose
        Dim window As New MainWindow()
        app.Run(window)
    End Sub

End Module
