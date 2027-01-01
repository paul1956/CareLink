' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class HighAlertsRecordTests

    Private Shared Function CreateTable(ParamArray rows As String()()) As StringTable
        Dim table As New StringTable()
        For Each row As String() In rows
            table.Add(r:=New StringTable.Row(columns:=row.ToList()))
        Next
        Return table
    End Function

    <Fact>
    Public Sub DisabledAlertsDoNotProducePlaceholderRows()
#Disable Warning CA1861 ' Avoid constant arrays as arguments
        Dim sTable As StringTable = CreateTable(
            {"Start High Time (mg/dL)",
                  "Alert On High",
                  "Alert Before High",
                  "Rise Alert Limit"},
                 {"", "", "", ""})
#Enable Warning CA1861 ' Avoid constant arrays as arguments
        Dim alerts As New HighAlertsRecord()

        alerts.InitializeFromStringTable(sTable, listOfAllTextLines:=New List(Of String) From {
            "High Alerts Off (Snooze 1:00)"})

        Assert.Empty(collection:=alerts.HighAlert)
        Assert.Equal(expected:="Off",
                     actual:=alerts.SnoozeOn)
        Assert.Equal(expected:=TimeSpan.Parse(s:="01:00:00"),
                     actual:=alerts.SnoozeTime)
    End Sub

    <Theory>
    <InlineData("High Alerts Off")>
    <InlineData("High Alerts Off (Snooze)")>
    <InlineData("High Alerts Off (Snooze   )")>
    <InlineData("High Alerts Off (Snooze N/A)")>
    Public Sub DisabledAlertsPermitUnavailableSnooze(line As String)
#Disable Warning CA1861 ' Avoid constant arrays as arguments
        Dim sTable As StringTable = CreateTable(
            {"Start High Time (mg/dL)", "Alert On High", "Alert Before High", "Rise Alert Limit"},
            {"0:00 165", "x", "", ""})
#Enable Warning CA1861 ' Avoid constant arrays as arguments
        Dim alerts As New HighAlertsRecord()

        alerts.InitializeFromStringTable(sTable, listOfAllTextLines:=New List(Of String) From {line})

        alerts.SnoozeOn.Should().Be(expected:="Off")
        alerts.SnoozeTime.HasValue.Should().BeFalse()
        alerts.HighAlert.Should().ContainSingle()
        alerts.HighAlert(index:=0).SnoozeTime.HasValue.Should().BeFalse()
    End Sub

    <Fact>
    Public Sub DisabledAlertsPreserveZeroSnooze()
        Dim rows As String() = {"Start High Time (mg/dL)"}
        Dim sTable As StringTable = CreateTable(rows)
        Dim alerts As New HighAlertsRecord()

        alerts.InitializeFromStringTable(sTable, listOfAllTextLines:=New List(Of String) From {
            "High Alerts Off (Snooze 0:00)"})

        alerts.SnoozeTime.HasValue.Should().BeTrue()
        alerts.SnoozeTime.Value.Should().Be(expected:=TimeSpan.Zero)
    End Sub

    <Fact>
    Public Sub DisabledAlertsWithConfiguredRowsRetainOffState()
#Disable Warning CA1861 ' Avoid constant arrays as arguments
        Dim sTable As StringTable = CreateTable(
            {"Start High Time (mg/dL)",
                  "Alert On High",
                  "Alert Before High",
                  "Rise Alert Limit"},
                 {"0:00 165", "x", "", ""})
#Enable Warning CA1861 ' Avoid constant arrays as arguments
        Dim alerts As New HighAlertsRecord()

        alerts.InitializeFromStringTable(sTable, listOfAllTextLines:=New List(Of String) From
                                         {"High Alerts Off (Snooze 1:00)"})

        Dim alert As HighAlertRecord = Assert.Single(collection:=alerts.HighAlert)
        Assert.Equal(expected:="Off",
                     actual:=alert.SnoozeOn)
        Assert.Equal(expected:=TimeSpan.Parse(s:="01:00:00"),
                     actual:=alert.SnoozeTime)
    End Sub

    <Theory>
    <InlineData("High Alerts On")>
    <InlineData("High Alerts On (Snooze )")>
    <InlineData("High Alerts On (Snooze N/A)")>
    <InlineData("High Alerts Off (Snooze invalid)")>
    <InlineData("High Alerts Off (Snooze 1:99)")>
    <InlineData("High Alerts Off (Snooze 1:00")>
    Public Sub InvalidOrMissingRequiredSnoozeRaisesAnError(line As String)
        ArgumentNullException.ThrowIfNull(argument:=line)
        Dim rows As String() = {"Start High Time (mg/dL)"}
        Dim sTable As StringTable = CreateTable(rows)
        Dim alerts As New HighAlertsRecord()
        Dim action As Action =
            Sub()
                alerts.InitializeFromStringTable(sTable, listOfAllTextLines:=New List(Of String) From {line})
            End Sub

        action.Should().Throw(Of InvalidDataException)()
    End Sub

    <Fact>
    Public Sub MalformedRowRaisesAnError()
#Disable Warning CA1861 ' Avoid constant arrays as arguments
        Dim sTable As StringTable = CreateTable(
            {"Start High Time (mg/dL)",
                  "Alert On High",
                  "Alert Before High",
                  "Rise Alert Limit"},
                 {"0:00 165", "x"})
#Enable Warning CA1861 ' Avoid constant arrays as arguments
        Dim alerts As New HighAlertsRecord()

        Dim testCode As Action =
            Sub()
                Dim listOfAllTextLines As New List(Of String) From
                    {"High Alerts On (Snooze 1:00)"}
                alerts.InitializeFromStringTable(sTable, listOfAllTextLines)
            End Sub
        Assert.Throws(Of InvalidDataException)(testCode)
    End Sub

    <Fact>
    Public Sub MissingSnoozeInformationRaisesAnError()
        Dim rows As String() =
            {"Start High Time (mg/dL)",
             "Alert On High",
             "Alert Before High",
             "Rise Alert Limit"}
        Dim sTable As StringTable = CreateTable(rows)
        Dim alerts As New HighAlertsRecord()

        Dim testCode As Action =
            Sub()
                Dim listOfAllTextLines As New List(Of String) From
                    {"High Alerts"}
                alerts.InitializeFromStringTable(sTable, listOfAllTextLines)
            End Sub
        Assert.Throws(Of InvalidDataException)(testCode)
    End Sub

    <Fact>
    Public Sub SingleLastRowPreservesColumnsAndEndsAtMidnight()
#Disable Warning CA1861 ' Avoid constant arrays as arguments
        Dim sTable As StringTable = CreateTable(
            {"Start High Time (mg/dL)",
                  "Alert On High",
                  "Alert Before High",
                  "Rise Alert Limit"},
                 {"0:00 165", "x", "", ""})
#Enable Warning CA1861 ' Avoid constant arrays as arguments
        Dim alerts As New HighAlertsRecord()

        alerts.InitializeFromStringTable(sTable, listOfAllTextLines:=New List(Of String) From {
            "High Alerts On (Snooze 1:00)"})

        Dim alert As HighAlertRecord = Assert.Single(collection:=alerts.HighAlert)
        Assert.True(condition:=alert.IsValid)
        Assert.Equal(expected:="True",
                     actual:=alert.AlertOnHigh)
        Assert.Equal(expected:="False",
                     actual:=alert.AlertBeforeHigh)
        Assert.Equal(expected:="False",
                     actual:=alert.RiseAlert)
        Assert.Equal(expected:="On",
                     actual:=alert.SnoozeOn)
        Assert.Equal(expected:=TimeSpan.Parse(s:="01:00:00"),
                     actual:=alert.SnoozeTime)
        Assert.Equal(expected:="mg/dL",
                     actual:=alert.ValueUnits)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=alert.End)
    End Sub

End Class
