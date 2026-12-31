Imports System
Imports System.Collections.Generic

Public Class TemplateItem
    Public Property Id As String = ""
    Public Property Name As String = ""
    Public Property Description As String = ""
    Public Property Zones As List(Of Zone) = New List(Of Zone)()

    Public Overrides Function ToString() As String
        Return Name & If(String.IsNullOrEmpty(Description), "", "  —  " & Description)
    End Function
End Class

' Layout templates + demo content. Mirrors shared/cms-core.js (web) so
' a layout built anywhere looks the same everywhere.
Public Module Templates

    Private Function Z(type As String, x As Double, y As Double, w As Double, h As Double,
                       content As String, fontSize As Double, color As String, bg As String,
                       Optional align As String = "center",
                       Optional weight As Double = 600,
                       Optional radius As Double = 12,
                       Optional fit As String = "cover") As Zone
        Dim zone As New Zone()
        zone.Type = type
        zone.X = x : zone.Y = y : zone.W = w : zone.H = h
        zone.Content = content
        zone.Style.FontSize = fontSize
        zone.Style.Color = color
        zone.Style.Bg = bg
        zone.Style.Align = align
        zone.Style.FontWeight = weight
        zone.Style.BorderRadius = radius
        zone.Style.ObjectFit = fit
        Return zone
    End Function

    Public Function GetAll() As List(Of TemplateItem)
        Dim list As New List(Of TemplateItem)()

        list.Add(New TemplateItem With {
            .Id = "tpl_full", .Name = "Full Screen", .Description = "One big zone",
            .Zones = New List(Of Zone)(New Zone() {
                Z("image", 0, 0, 100, 100, "", 24, "#FFFFFF", "transparent", "center", 600, 0, "cover")})})

        list.Add(New TemplateItem With {
            .Id = "tpl_split", .Name = "Split 50/50", .Description = "Text left, media right",
            .Zones = New List(Of Zone)(New Zone() {
                Z("text", 4, 10, 44, 80, "Headline", 48, "#0F172A", "#F1F5F9", "left", 800, 12),
                Z("image", 52, 10, 44, 80, "", 24, "#FFFFFF", "#E2E8F0", "center", 600, 12, "cover")})})

        list.Add(New TemplateItem With {
            .Id = "tpl_header", .Name = "Header + Content + Ticker", .Description = "Classic signage",
            .Zones = New List(Of Zone)(New Zone() {
                Z("text", 0, 0, 100, 14, "HEADER", 40, "#FFFFFF", "#0F172A", "center", 800, 0),
                Z("image", 4, 18, 92, 70, "", 24, "#FFFFFF", "#E2E8F0", "center", 600, 12, "cover"),
                Z("ticker", 0, 92, 100, 8, "Breaking news • ", 22, "#FFFFFF", "#DC2626", "left", 600, 0)})})

        Dim gridZones As New List(Of Zone)()
        Dim gx = New Double() {2, 51, 2, 51}
        Dim gy = New Double() {4, 4, 51, 51}
        Dim gc = New String() {"#0EA5E9", "#8B5CF6", "#10B981", "#F59E0B"}
        For i = 0 To 3
            gridZones.Add(Z("image", gx(i), gy(i), 47, 45, "", 24, "#FFFFFF", gc(i), "center", 700, 12, "cover"))
        Next
        list.Add(New TemplateItem With {
            .Id = "tpl_grid4", .Name = "4-Grid", .Description = "Four equal tiles", .Zones = gridZones})

        list.Add(New TemplateItem With {
            .Id = "tpl_clock", .Name = "Clock Board", .Description = "Clock + date + text",
            .Zones = New List(Of Zone)(New Zone() {
                Z("clock", 25, 15, 50, 30, "", 96, "#FFFFFF", "#0F172A", "center", 800, 20),
                Z("date", 25, 50, 50, 12, "", 36, "#0F172A", "#E2E8F0", "center", 700, 12),
                Z("text", 15, 68, 70, 20, "Welcome — please check in at reception", 30, "#334155", "transparent", "center", 600, 0)})})

        list.Add(New TemplateItem With {
            .Id = "tpl_video", .Name = "Video Wall", .Description = "Full-screen video",
            .Zones = New List(Of Zone)(New Zone() {
                Z("video", 0, 0, 100, 100, "", 24, "#FFFFFF", "#000000", "center", 600, 0, "contain")})})

        Return list
    End Function

    Public Function DemoBundle() As Bundle
        Dim now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()

        Dim l1 = ModelFactory.NewLayout("Welcome Screen")
        l1.Width = 1920 : l1.Height = 1080 : l1.Duration = 12
        l1.Background.Type = "gradient"
        l1.Background.Value = "linear-gradient(135deg,#0F172A 0%,#1E3A5F 55%,#0EA5E9 130%)"
        l1.Zones = New List(Of Zone)(New Zone() {
            Z("text", 5, 8, 90, 18, "WELCOME", 72, "#FFFFFF", "transparent", "center", 800, 0),
            Z("text", 10, 28, 80, 12, "Digital Signage • Live from CmsSignage", 32, "#BAE6FD", "transparent", "center", 500, 0),
            Z("clock", 38, 45, 24, 14, "", 64, "#FFFFFF", "rgba(255,255,255,0.08)", "center", 700, 16),
            Z("ticker", 0, 92, 100, 8, "CmsSignage  •  Sender → Receiver over LAN IP  •  Upload content in the Sender app and publish to this screen  •  ", 22, "#FFFFFF", "#0284C7", "left", 600, 0)})
        l1.UpdatedAt = now

        Dim l2 = ModelFactory.NewLayout("Info Split")
        l2.Width = 1920 : l2.Height = 1080 : l2.Duration = 12
        l2.Background.Type = "color"
        l2.Background.Value = "#FFFFFF"
        l2.Zones = New List(Of Zone)(New Zone() {
            Z("text", 4, 6, 52, 14, "Today's Schedule", 44, "#0F172A", "transparent", "left", 800, 0),
            Z("text", 4, 22, 52, 60, "09:00  —  Opening & Welcome" & vbCrLf & "10:30  —  Keynote Session" & vbCrLf & "13:00  —  Lunch Break" & vbCrLf & "14:00  —  Product Showcase" & vbCrLf & "16:30  —  Q&A and Closing", 30, "#334155", "#F1F5F9", "left", 500, 12),
            Z("date", 60, 6, 36, 10, "", 28, "#FFFFFF", "#0F172A", "center", 700, 12),
            Z("shape", 60, 20, 36, 62, "", 20, "#FFFFFF", "#0EA5E9", "center", 700, 16)})
        l2.UpdatedAt = now

        Dim bundle As New Bundle()
        bundle.Layouts = New List(Of Layout)(New Layout() {l1, l2})
        bundle.Media = New List(Of MediaItem)()
        bundle.PublishedAt = now
        Return bundle
    End Function

End Module
