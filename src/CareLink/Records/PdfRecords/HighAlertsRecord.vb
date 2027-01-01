' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.Json.Serialization
Imports CareLink.PdfTimeSerialization

Public Class HighAlertsRecord

    Public Sub New()
    End Sub

    Public Sub New(sTable As StringTable, listOfAllTextLines As List(Of String))
        Me.InitializeFromStringTable(sTable, listOfAllTextLines)
    End Sub

    Public Property HighAlert As New List(Of HighAlertRecord)

    ''' <summary>
    '''  Gets or sets the legacy report's overall high-alert state.
    ''' </summary>
    Public Property SnoozeOn As String

    ''' <summary>
    '''  Gets or sets the legacy report's high-alert snooze duration, or <see langword="Nothing"/> when unavailable.
    ''' </summary>
    <JsonConverter(GetType(PdfDurationJsonConverter))>
    Public Property SnoozeTime As TimeSpan?

End Class
