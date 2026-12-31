Imports System
Imports System.Windows
Imports System.Windows.Markup

Partial Public Class App
    Inherits Application
    Implements IComponentConnector

    Public Sub InitializeComponent() Implements IComponentConnector.InitializeComponent
        Me.LoadComponent(Me, New Uri("/CmsSignage.Receiver;component/App.xaml", UriKind.Relative))
    End Sub

    Public Sub Connect(connectionId As Integer, target As Object) Implements IComponentConnector.Connect
    End Sub
End Class
