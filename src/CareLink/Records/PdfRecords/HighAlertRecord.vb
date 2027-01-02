' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.Json.Serialization
Imports CareLink.PdfTimeSerialization

Public Class HighAlertRecord

    Public Sub New(row As StringTable.Row, valueUnits As String)
        Me.InitializeFromRow(row, valueUnits)
    End Sub

    Public Sub New()
    End Sub

    ''' <summary>
    '''  Gets or sets the schedule end, or <see langword="Nothing"/> when unavailable.
    ''' </summary>
    <JsonConverter(GetType(PdfTimeOnlyJsonConverter))>
    Public Property [End] As TimeOnly?

    Public Property AlertBeforeHigh As String = "False"
    Public Property AlertOnHigh As String = "False"
    Public Property HighLimit As String
    Public Property IsValid As Boolean = False
    Public Property Name As String = ""
    Public Property MaxVolumeAtNight As String = ""
    Public Property RaiseLimit As String
    Public Property RiseAlert As String

    ''' <summary>
    '''  Gets or sets the snooze duration, or <see langword="Nothing"/> when unavailable.
    ''' </summary>
    <JsonConverter(GetType(PdfDurationJsonConverter))>
    Public Property SnoozeTime As TimeSpan?

    Public Property SnoozeOn As String = "Off"

    ''' <summary>
    '''  Gets or sets the schedule start, or <see langword="Nothing"/> when unavailable.
    ''' </summary>
    <JsonConverter(GetType(PdfTimeOnlyJsonConverter))>
    Public Property Start As TimeOnly?

    Public Property TimeBeforeHigh As String = "15 Min"
    Public Property ValueUnits As String
End Class
