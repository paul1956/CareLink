' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Runtime.ExceptionServices
Imports System.Threading
Imports System.Windows.Forms
Imports CareLink
Imports Xunit

<Collection("Sequential")>
Public Class PdfAlertDisplayTests

    Private Shared Sub RunOnSta(action As Action)
        Dim failure As Exception = Nothing
        Dim thread As New Thread(Sub()
                                     Try
                                         action()
                                     Catch ex As Exception
                                         failure = ex
                                     End Try
                                 End Sub)
        thread.SetApartmentState(state:=ApartmentState.STA)
        thread.Start()
        thread.Join()
        If failure IsNot Nothing Then
            ExceptionDispatchInfo.Capture(source:=failure).Throw()
        End If
    End Sub

    <Fact>
    Public Sub FlexReportStillDisplaysDayAndNightAlerts()
        RunOnSta(action:=Sub()
                             Dim path As String = IO.Path.Combine(GetTestDataPath(), "TestDataV202.pdf")
                             RequirePdfFixture(filePath:=path)
                             Using patient As New TestPatientScope(modelNumber:="MMT-8162"), text As New RichTextBox()
                                 Dim record As New PdfSettingsRecord(pdfFilePath:=path)
                                 Assert.True(condition:=record.IsValid)
                                 text.AlertSettings2LowAlert(pdf:=record)
                                 text.AlertSettings1HighAlert(pdf:=record)
                                 Assert.Contains(expectedSubstring:="Day",
                                                 actualString:=text.Text)
                                 Assert.Contains(expectedSubstring:="Night",
                                                 actualString:=text.Text)
                             End Using
                         End Sub)
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884", "165 mg/dL", "80 mg/dL")>
    <InlineData("Test08.pdf", "MMT-1884", "No alert rows", "No alert rows")>
    <InlineData("Test09.pdf", "MMT-1884", "200 mg/dL", "80 mg/dL")>
    Public Sub LegacyReportsDisplayAlertRowsAndReminders(fileName As String,
                                                         modelNumber As String,
                                                         highValue As String,
                                                         lowValue As String)
        RunOnSta(Sub()
                     Dim path As String = IO.Path.Combine(GetTestDataPath(), fileName)
                     RequirePdfFixture(filePath:=path)
                     Using patient As New TestPatientScope(modelNumber), text As New RichTextBox()
                         Dim record As New PdfSettingsRecord(pdfFilePath:=path)
                         Assert.True(condition:=record.IsValid)
                         text.AlertSettings2LowAlert(pdf:=record)
                         text.AlertSettings1HighAlert(pdf:=record)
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
                             Assert.Equal(expected:="1:00",
                                          actual:=record.HighAlerts.SnoozeTime)
                             Assert.Contains(expectedSubstring:="Off 1:00",
                                             actualString:=text.Text)
                         End If
                     End Using
                 End Sub)
    End Sub

End Class
