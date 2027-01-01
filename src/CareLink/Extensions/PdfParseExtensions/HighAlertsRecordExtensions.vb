' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Runtime.CompilerServices
Imports System.Text.RegularExpressions

Public Module HighAlertsRecordExtensions

    Private Const OptionsCaseCulture As RegexOptions =
        RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant

    <Extension>
    Public Sub InitializeFromStringTable(this As HighAlertsRecord,
                                         sTable As StringTable,
                                         listOfAllTextLines As List(Of String))
        ArgumentNullException.ThrowIfNull(argument:=sTable)
        ArgumentNullException.ThrowIfNull(argument:=listOfAllTextLines)
        If Not sTable.IsValid OrElse sTable.Rows(index:=0).Columns.Count = 0 Then
            Throw New InvalidDataException(message:="The high-alert table has no header.")
        End If

        Dim snoozeLine As String = listOfAllTextLines.FindLine(searchWord:="High Alerts")
        Dim snooze As Match = Regex.Match(input:=snoozeLine,
                                          pattern:="High Alerts\s+(On|Off)\b" &
                                                   "(?:\s+\(Snooze(?:\s+([^)]*?))?\s*\))?" &
                                                   "(?!\s*\(Snooze\b)",
                                          options:=OptionsCaseCulture)
        If Not snooze.Success Then
            Throw New InvalidDataException(message:="The high-alert state and snooze time were not found.")
        End If

        Dim snoozeOn As String = If(snooze.Groups(groupnum:=1).Value.Equals(value:="On", ComparisonType),
                                    "On",
                                    "Off")
        Dim durationText As String = snooze.Groups(groupnum:=2).Value.Trim()
        Dim snoozeTime As TimeSpan? = Nothing
        If String.IsNullOrEmpty(value:=durationText) OrElse durationText.Equals(value:="N/A", ComparisonType) Then
            If snoozeOn = "On" Then
                Throw New InvalidDataException(message:="An enabled high alert requires a snooze duration.")
            End If
        Else
            Dim duration As TimeSpan
            If Not Regex.IsMatch(input:=durationText, pattern:="^\d{1,2}:\d{2}$") OrElse
               Not TimeSpan.TryParse(s:=durationText, result:=duration) Then
                Throw New InvalidDataException(message:="The high-alert snooze duration is invalid.")
            End If
            snoozeTime = duration
        End If
        Dim valueUnits As String = sTable.Rows(index:=0).Columns(index:=0).
            Replace(oldValue:="Start High Time (", newValue:="").Trim(trimChar:=")"c)
        this.SnoozeOn = snoozeOn
        this.SnoozeTime = snoozeTime
        this.HighAlert.Clear()
        For index As Integer = 1 To sTable.Rows.Count - 1
            Dim row As StringTable.Row = sTable.Rows(index)
            If row.Columns.Count = 0 Then
                Throw New InvalidDataException(message:="A high-alert row has no columns.")
            End If
            If String.IsNullOrWhiteSpace(value:=row.Columns(index:=0)) Then
                Exit For
            End If

            Dim item As New HighAlertRecord(row, valueUnits) With {
                .SnoozeOn = snoozeOn,
                .SnoozeTime = snoozeTime}
            Dim nextStart As String = String.Empty
            If index + 1 < sTable.Rows.Count AndAlso sTable.Rows(index:=index + 1).Columns.Count > 0 Then
                nextStart = sTable.Rows(index:=index + 1).Columns(index:=0)
            End If
            item.End = If(String.IsNullOrWhiteSpace(value:=nextStart),
                          Midnight,
                          TimeOnly.Parse(s:=nextStart.Split(separator:=" "c, Options)(0)))
            this.HighAlert.Add(item)
        Next
    End Sub

End Module
