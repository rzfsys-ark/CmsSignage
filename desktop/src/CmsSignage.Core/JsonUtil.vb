Imports System
Imports System.Text.Json

' Shared JSON settings — camelCase so the desktop apps speak
' exactly the same JSON as the web/Android apps and the hub.
Public Module JsonUtil

    Private ReadOnly _options As JsonSerializerOptions = CreateOptions()

    Public ReadOnly Property Options As JsonSerializerOptions
        Get
            Return _options
        End Get
    End Property

    Private Function CreateOptions() As JsonSerializerOptions
        Dim o As New JsonSerializerOptions()
        o.PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        o.PropertyNameCaseInsensitive = True
        o.WriteIndented = True
        o.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        Return o
    End Function

    Public Function Serialize(Of T)(value As T) As String
        Return JsonSerializer.Serialize(Of T)(value, _options)
    End Function

    ''' <summary>Serialize using the runtime type (for Object-typed payloads).</summary>
    Public Function SerializeObject(value As Object) As String
        If value Is Nothing Then Return "null"
        Return JsonSerializer.Serialize(value, value.GetType(), _options)
    End Function

    Public Function Deserialize(Of T)(json As String) As T
        If String.IsNullOrWhiteSpace(json) Then Return Nothing
        Return JsonSerializer.Deserialize(Of T)(json, _options)
    End Function

    Public Function DeepClone(Of T)(value As T) As T
        If value Is Nothing Then Return Nothing
        Return Deserialize(Of T)(Serialize(Of T)(value))
    End Function

End Module
