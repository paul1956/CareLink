' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.Runtime.ExceptionServices
Imports System.Threading
Imports System.Windows.Forms
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class PdfAlertDisplayTests

    Private Shared Sub RunOnSta(action As Action)
        Dim failure As Exception = Nothing
        Dim start As ThreadStart =
            Sub()
                Try
                    action()
                Catch ex As Exception
                    failure = ex
                End Try
            End Sub

        Dim thread As New Thread(start)
        thread.SetApartmentState(state:=ApartmentState.STA)
        thread.Start()
        thread.Join()
        If failure IsNot Nothing Then
            ExceptionDispatchInfo.Capture(source:=failure).Throw()
        End If
    End Sub

    <Fact>
    Public Sub DisabledSetChangeReminderOmitsDuration()
        Dim action As Action =
            Sub()
                Dim record As New PdfSettingsRecord()
                record.Reminders.SetChange = New AlertRecord(onOff:="Off", duration:=TimeSpan.Zero)
                Using text As New RichTextBox()
                    text.AlertSettings4Reminders(pdf:=record)
                    text.Text.Should().NotContain(unexpected:="0 hrs")
                End Using
            End Sub

        RunOnSta(action)
    End Sub

    <Fact>
    Public Sub FlexReportStillDisplaysDayAndNightAlerts()
        Dim action As Action =
            Sub()
                Dim path As String = GetPdfFixturePath(fileName:="TestDataV202.pdf")
                RequirePdfFixture(filePath:=path)
                Using patient As New TestPatientScope(modelNumber:="MMT-8162"), text As New RichTextBox()
                    Dim record As New PdfSettingsRecord(pdfFilePath:=path)
                    Assert.True(condition:=record.IsValid)
                    text.AlertSettings2LowAlert(pdf:=record)
                    text.Text.Should().Contain(expected:="N/A")
                    text.Clear()
                    text.AlertSettings1HighAlert(pdf:=record)
                    text.Text.Should().Contain(expected:="N/A")
                    Assert.Contains(expectedSubstring:="Day",
                                    actualString:=text.Text)
                    Assert.Contains(expectedSubstring:="Night",
                                    actualString:=text.Text)
                End Using
            End Sub

        RunOnSta(action)
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884", "165 mg/dL", "80 mg/dL")>
    <InlineData("Test08.pdf", "MMT-1884", "No alert rows", "No alert rows")>
    <InlineData("Test09.pdf", "MMT-1884", "200 mg/dL", "80 mg/dL")>
    Public Sub LegacyReportsDisplayAlertRowsAndReminders(fileName As String,
                                                         modelNumber As String,
                                                         highValue As String,
                                                         lowValue As String)
        Dim action As Action =
            Sub()
                Dim path As String = GetPdfFixturePath(fileName)
                RequirePdfFixture(filePath:=path)
                Using patient As New TestPatientScope(modelNumber), text As New RichTextBox()
                    Dim record As New PdfSettingsRecord(pdfFilePath:=path)
                    Assert.True(condition:=record.IsValid)
                    text.AlertSettings2LowAlert(pdf:=record, format:="HH:mm")
                    text.AlertSettings1HighAlert(pdf:=record, format:="HH:mm")
                    text.AlertSettings4Reminders(pdf:=record)
                    Assert.Contains(expectedSubstring:=highValue,
                                    actualString:=text.Text)
                    Assert.Contains(expectedSubstring:=lowValue,
                                    actualString:=text.Text)
                    Assert.Contains(expectedSubstring:="Sensor On:",
                                    actualString:=text.Text)
                    If fileName = "Test09.pdf" Then
                        Assert.Contains(expectedSubstring:="14:00",
                                        actualString:=text.Text)
                    End If
                    If fileName = "Test08.pdf" Then
                        Assert.Equal(expected:="Off",
                                     actual:=record.HighAlerts.SnoozeOn)
                        Assert.Equal(expected:=TimeSpan.Parse(s:="01:00:00"),
                                     actual:=record.HighAlerts.SnoozeTime)
                        Assert.Contains(expectedSubstring:="Off 1:00",
                                        actualString:=text.Text)
                    End If
                End Using
            End Sub

        RunOnSta(action)
    End Sub

    <Theory>
    <InlineData("Test09.pdf", "MMT-1884", "HH:mm", "14:05")>
    <InlineData("Test09.pdf", "MMT-1884", "hh:mm tt", "02:05 PM")>
    <InlineData("TestDataV202.pdf", "MMT-8162", "HH:mm", "14:05")>
    <InlineData("TestDataV202.pdf", "MMT-8162", "hh:mm tt", "02:05 PM")>
    Public Sub AlertStartsUseRequestedTimeFormat(fileName As String, modelNumber As String,
                                                 format As String, expected As String)
        Dim action As Action =
            Sub()
                Dim previousCulture As CultureInfo = CultureInfo.CurrentCulture
                Try
                    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name:="en-US")
                    Dim path As String = GetPdfFixturePath(fileName)
                    RequirePdfFixture(filePath:=path)
                    Using patient As New TestPatientScope(modelNumber), text As New RichTextBox()
                        Dim record As New PdfSettingsRecord(pdfFilePath:=path)
                        record.HighAlerts.HighAlert(index:=0).Start = New TimeOnly(hour:=14, minute:=5)
                        record.LowAlerts.LowAlert(index:=0).Start = New TimeOnly(hour:=14, minute:=5)
                        If record.IsFlex Then
                            record.HighAlerts.HighAlert(index:=1).Start = Nothing
                            record.LowAlerts.LowAlert(index:=1).Start = Nothing
                        End If
                        text.AlertSettings1HighAlert(pdf:=record, format)
                        text.Text.Should().Contain(expected)
                        If record.IsFlex Then text.Text.Should().Contain(expected:="N/A")
                        text.Clear()
                        text.AlertSettings2LowAlert(pdf:=record, format)
                        text.Text.Should().Contain(expected)
                        If record.IsFlex Then text.Text.Should().Contain(expected:="N/A")
                    End Using
                Finally
                    CultureInfo.CurrentCulture = previousCulture
                End Try
            End Sub

        RunOnSta(action)
    End Sub

    <Theory>
    <InlineData(False, False, "Off N/A")>
    <InlineData(True, False, "Off N/A")>
    <InlineData(False, True, "Off 0:00")>
    <InlineData(True, True, "Off 0:00")>
    Public Sub LegacySnoozeDisplayDistinguishesUnavailableAndZero(hasRow As Boolean,
                                                                  hasDuration As Boolean,
                                                                  expected As String)
        Dim action As Action =
            Sub()
                Dim record As New PdfSettingsRecord()
                Dim duration As TimeSpan? =
                    If(hasDuration,
                       CType(TimeSpan.Zero, TimeSpan?),
                       Nothing)
                record.HighAlerts.SnoozeOn = "Off"
                record.HighAlerts.SnoozeTime = duration
                If hasRow Then
                    record.HighAlerts.HighAlert.Add(item:=New HighAlertRecord With {
                        .RiseAlert = "False",
                        .SnoozeOn = "Off",
                        .SnoozeTime = duration})
                End If
                Using text As New RichTextBox()
                    text.AlertSettings1HighAlert(pdf:=record)
                    text.Text.Should().Contain(expected)
                End Using
            End Sub

        RunOnSta(action)
    End Sub

    <Fact>
    Public Sub SetChangeReminderDisplaysDays()
        Dim action As Action =
            Sub()
                Dim record As New PdfSettingsRecord()
                record.Reminders.SetChange =
                    New AlertRecord(onOff:="On", duration:=TimeSpan.FromDays(value:=3))
                Using text As New RichTextBox()
                    text.AlertSettings4Reminders(pdf:=record)
                    text.Text.Should().Contain(expected:="3 days")
                End Using
            End Sub

        RunOnSta(action)
    End Sub

End Class
