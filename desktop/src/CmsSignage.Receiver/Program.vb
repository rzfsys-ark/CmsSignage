Imports System
Imports System.Windows

' Explicit entry point (avoids the VB SDK App.xaml code-generation quirk
' BC30149: Class 'App' must implement InitializeComponent).
Module Program

    <STAThread()>
    Sub Main()
        Dim app As New Application()
        app.ShutdownMode = ShutdownMode.OnMainWindowClose
        Dim window As New MainWindow()
        app.Run(window)
    End Sub

End Module
