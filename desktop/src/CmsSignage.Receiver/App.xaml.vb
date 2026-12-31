Imports System
Imports System.Windows
Imports System.Windows.Markup

' The VB markup generator declares this class as implementing
' IComponentConnector (in App.g.vb) but does not emit the required
' InitializeComponent() implementation in this configuration
' (BC30149). Supply it explicitly here.
Partial Public Class App
    Inherits Application
    Implements IComponentConnector

    Public Sub InitializeComponent() Implements IComponentConnector.InitializeComponent
        Me.LoadComponent(Me, New Uri("/CmsSignage.Receiver;component/App.xaml", UriKind.Relative))
    End Sub
End Class
