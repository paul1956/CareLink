' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.Json.Serialization
Imports CareLink.PdfTimeSerialization

<DebuggerDisplay("{GetDebuggerDisplay(),nq}")>
Public Class LowAlertsRecord

    Public Sub New(sTable As StringTable, listOfAllTextLines As List(Of String))
        Me.InitializeFromStringTable(sTable, listOfAllTextLines)
    End Sub

    Public Sub New()
    End Sub

    Public Property LowAlert As New List(Of LowAlertRecord)

    Public Property SnoozeOn As String = "Off"

    <JsonConverter(GetType(PdfDurationJsonConverter))>
    Public Property SnoozeTime As TimeSpan

    Private Function GetDebuggerDisplay() As String
        Return Me.ToString()
    End Function

    ''' <summary>
    '''  Gets the <see cref="LowAlertRecord"/> that applies to the specified time.
    ''' </summary>
    ''' <param name="triggerTime">The time to check.</param>
    ''' <returns>
    '''  The matching <see cref="LowAlertRecord"/>;
    '''  otherwise <see langword="Nothing"/> if none found.
    ''' </returns>
    ''' <remarks>
    '''  <para>
    '''   Flex Day and Night starts define the schedule boundaries; an unavailable Night means Day is all-day.
    '''  </para>
    ''' </remarks>
    Public Shared Function GetLowAlertRecord(triggerTime As TimeOnly) As LowAlertRecord
        Dim alerts As List(Of LowAlertRecord) = CurrentPdf.LowAlerts.LowAlert
        If alerts.Count = 1 Then
            Dim alert As LowAlertRecord = alerts(index:=0)
            Return If(alert.Start.HasValue, alert, Nothing)
        End If
        If CurrentPdf.IsFlex AndAlso alerts.Count = 2 Then
            Dim day As LowAlertRecord = alerts(index:=0)
            Dim night As LowAlertRecord = alerts(index:=1)
            If Not day.Start.HasValue Then Return Nothing
            If Not night.Start.HasValue Then Return day
            If triggerTime.IsBetween(day.Start.Value, [end]:=night.Start.Value) Then Return day
            If triggerTime.IsBetween(night.Start.Value, [end]:=day.Start.Value) Then Return night
            Return Nothing
        End If
        For Each alert As LowAlertRecord In alerts
            If alert.Start.HasValue AndAlso alert.End.HasValue AndAlso
               triggerTime.IsBetween(alert.Start.Value, [end]:=alert.End.Value) Then
                Return alert
            End If
        Next
        Return Nothing
    End Function

    Public Overrides Function ToString() As String
        Return If(Me.SnoozeOn = "On", _SnoozeTime.ToFormattedTimeSpan(unit:="hr"), "Off")
    End Function

End Class
