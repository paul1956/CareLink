' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.Json.Serialization
Imports UglyToad.PdfPig.Core
Imports UglyToad.PdfPig.Exceptions
Imports UglyToad.PdfPig.Fonts

Public Class PdfSettingsRecord

    ''' <summary>
    ''' Whether parsing succeeded. Mutable within this class only.
    ''' </summary>
    Private ReadOnly _isValid As Boolean = False

    ''' <summary>
    ''' Initializes an empty PdfSettingsRecord without parsing a file.
    ''' Use this constructor in tests or when you want to populate fields manually.
    ''' Visible to the test assembly via InternalsVisibleTo; not public to external consumers.
    ''' </summary>
    Friend Sub New()
        ' Intentionally do not perform parsing. Fields are left at their defaults.
    End Sub

    ''' <summary>
    '''  Initializes a new instance of the <see cref="PdfSettingsRecord"/> class
    '''  by extracting data from the specified PDF file.
    ''' </summary>
    ''' <param name="pdfFilePath">
    '''  The full path to the PDF file containing device settings.
    ''' </param>
    Public Sub New(pdfFilePath As String)
        Try
            Parse(record:=Me, pdfFilePath)
        Catch ex As Exception When TypeOf ex Is IOException OrElse
                                   TypeOf ex Is InvalidDataException OrElse
                                   TypeOf ex Is UnauthorizedAccessException OrElse
                                   TypeOf ex Is ArgumentException OrElse
                                   TypeOf ex Is InvalidOperationException OrElse
                                   TypeOf ex Is FormatException OrElse
                                   TypeOf ex Is OverflowException OrElse
                                   TypeOf ex Is IndexOutOfRangeException OrElse
                                   TypeOf ex Is KeyNotFoundException OrElse
                                   TypeOf ex Is NotSupportedException OrElse
                                   TypeOf ex Is NullReferenceException OrElse
                                   TypeOf ex Is PdfDocumentFormatException OrElse
                                   TypeOf ex Is PdfDocumentStackDepthException OrElse
                                   TypeOf ex Is PdfDocumentEncryptedException OrElse
                                   TypeOf ex Is InvalidFontFormatException OrElse
                                   TypeOf ex Is CorruptCompressedDataException
            _isValid = False
            Me.ParseError = "The PDF could not be read as a supported CareLink device settings report."
            LogMessage(message:=$"Device settings PDF rejected ({ex.GetType().Name}).",
                       level:=LogLevel.WarningLevel)
        End Try
    End Sub

    Public Property About As New AboutRecord

    Public Property AppSettings As New AppSettingsRecord

    Public Property Basal As New PumpBasalRecord

    Public Property Bolus As New DeviceBolusRecord

    ''' <summary>
    '''  The detected device family (e.g., "MiniMed Flex").
    ''' </summary>
    Public Property DeviceFamily As String

    ''' <summary>
    '''  The detected device model (e.g., "MMT-????").
    ''' </summary>
    Public Property DeviceModel As String

    Public Property HighAlerts As New HighAlertsRecord

    Public Property IsFlex As Boolean = False

    Public ReadOnly Property IsValid As Boolean
        Get
            Return _isValid
        End Get
    End Property

    Public Property LowAlerts As New LowAlertsRecord

    Public Property Notes As New NotesRecord

    ''' <summary>
    '''  Gets a user-safe explanation when the settings PDF could not be read.
    ''' </summary>
    <JsonIgnore>
    Public ReadOnly Property ParseError As String

    Public Property PresetBolus As New Dictionary(Of String, PresetBolusRecord)(Comparer) From {
                {"Bolus 1", New PresetBolusRecord},
                {"Breakfast", New PresetBolusRecord},
                {"Dinner", New PresetBolusRecord},
                {"Lunch", New PresetBolusRecord},
                {"Snack", New PresetBolusRecord},
                {"Bolus 2", New PresetBolusRecord},
                {"Bolus 3", New PresetBolusRecord},
                {"Bolus 4", New PresetBolusRecord}}

    Public Property PresetTemp As New Dictionary(Of String, PresetTempRecord)(Comparer) From {
                {"High Activity", New PresetTempRecord},
                {"Moderate Activity", New PresetTempRecord},
                {"Low Activity", New PresetTempRecord},
                {"Sick", New PresetTempRecord},
                {"Temp 1", New PresetTempRecord},
                {"Temp 2", New PresetTempRecord},
                {"Temp 3", New PresetTempRecord},
                {"Temp 4", New PresetTempRecord}
            }

    Public Property Reminders As New RemindersRecord()

    Public Property Sensor As New SensorRecord

    Public Property SmartGuard As New SmartGuardRecord

    Public Property UserName As String

    Public Property Utilities As New UtilitiesRecord

    Public Shared Sub GetSnoozeInfo(listOfAllTextLines As List(Of String),
                                    target As String,
                                    ByRef snoozeOn As String,
                                    ByRef snoozeTime As String)

        Dim snoozeLine As String
        snoozeOn = "Off"
        snoozeLine = listOfAllTextLines.FindLine(searchWord:=target)
        Dim index As Integer = snoozeLine.IndexOf(value:=")"c)
        If index >= 0 Then
            snoozeLine = snoozeLine.Substring(startIndex:=0, length:=index + 1)
            index = snoozeLine.IndexOf(value:="Snooze ")
            snoozeLine = snoozeLine.Substring(startIndex:=index).Trim(trimChar:=")"c)
            Dim splitSnoozeLine As String() = snoozeLine.Split(separator:=" ", Options)
            If splitSnoozeLine.Length = 2 Then
                snoozeOn = "On"
                snoozeTime = splitSnoozeLine(1)
            Else
                Debugger.Break()
            End If
        Else
            Debugger.Break()
        End If
    End Sub

End Class
