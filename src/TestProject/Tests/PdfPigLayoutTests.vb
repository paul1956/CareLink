' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.IO
Imports System.Text.Json
Imports CareLink
Imports FluentAssertions
Imports UglyToad.PdfPig.Core
Imports UglyToad.PdfPig.Fonts.Standard14Fonts
Imports UglyToad.PdfPig.Writer
Imports Xunit

<Collection("Sequential")>
Public Class PdfPigLayoutTests

    Private Shared Function IsOptionalAlertTime(path As String) As Boolean
        Dim highAlert As Boolean = path.StartsWith(value:="$.HighAlerts.HighAlert[", ComparisonType)
        Dim lowAlert As Boolean = path.StartsWith(value:="$.LowAlerts.LowAlert[", ComparisonType)
        Return ((highAlert OrElse lowAlert) AndAlso path.EndsWith(value:=".Start", ComparisonType)) OrElse
               (highAlert AndAlso path.EndsWith(value:=".SnoozeTime", ComparisonType))
    End Function

    Private Shared Function TryFormatRecordedPdfTime(path As String,
                                                     value As String,
                                                     ByRef formatted As String) As Boolean
        Dim isHighAlert As Boolean = path.StartsWith(value:="$.HighAlerts.HighAlert[", ComparisonType)
        Dim isLowAlert As Boolean = path.StartsWith(value:="$.LowAlerts.LowAlert[", ComparisonType)
        Dim isClock As Boolean =
            ((isHighAlert OrElse isLowAlert) AndAlso
             (path.EndsWith(value:=".Start", ComparisonType) OrElse
              path.EndsWith(value:=".End", ComparisonType))) OrElse
            (path.StartsWith(value:="$.Basal.NamedBasal.", ComparisonType) AndAlso
             path.Contains(value:=".BasalRates[", ComparisonType) AndAlso
             path.EndsWith(value:=".Time", ComparisonType)) OrElse
            ((path.StartsWith(value:="$.Bolus.BloodGlucoseTarget[", ComparisonType) OrElse
              path.StartsWith(value:="$.Bolus.DeviceCarbohydrateRatios[", ComparisonType) OrElse
              path.StartsWith(value:="$.Bolus.InsulinSensitivity[", ComparisonType)) AndAlso
             path.EndsWith(value:=".Time", ComparisonType))
        If isClock Then
            Dim clock As TimeOnly
            If TimeOnly.TryParse(s:=value,
                                 provider:=CultureInfo.InvariantCulture,
                                 style:=DateTimeStyles.None,
                                 result:=clock) AndAlso
               clock.Ticks Mod TimeSpan.TicksPerMinute = 0 Then
                formatted = clock.ToString(format:="H:mm", provider:=CultureInfo.InvariantCulture)
                Return True
            End If
            Return False
        End If

        Dim isDuration As Boolean =
            path = "$.HighAlerts.SnoozeTime" OrElse path = "$.LowAlerts.SnoozeTime" OrElse
            (isHighAlert AndAlso path.EndsWith(value:=".SnoozeTime", ComparisonType)) OrElse
            (path.StartsWith(value:="$.PresetTemp.", ComparisonType) AndAlso
             path.EndsWith(value:=".Duration", ComparisonType)) OrElse
            path = "$.Reminders.SetChange.Duration" OrElse path = "$.Reminders.LowPumpBattery.Duration" OrElse
            path = "$.Utilities.AutoSuspend.Time"
        If Not isDuration Then Return False
        If value.EndsWith(value:=" hours", ComparisonType) Then
            value = value.Substring(startIndex:=0, length:=value.Length - " hours".Length).Trim()
        End If
        Dim duration As TimeSpan
        If Not TimeSpan.TryParse(input:=value, formatProvider:=CultureInfo.InvariantCulture, result:=duration) OrElse
           duration < TimeSpan.Zero OrElse duration.Ticks Mod TimeSpan.TicksPerMinute <> 0 Then
            Return False
        End If
        Dim format As String = If(duration.Days > 0, "d\.hh\:mm", "h\:mm")
        formatted = duration.ToString(format, formatProvider:=CultureInfo.InvariantCulture)
        Return True
    End Function

    Friend Shared Sub CompareElements(expected As JsonElement,
                                               actual As JsonElement,
                                       path As String,
                                       differences As List(Of String))
        If expected.ValueKind = JsonValueKind.String AndAlso actual.ValueKind = JsonValueKind.Null AndAlso
           IsOptionalAlertTime(path) AndAlso
           String.Equals(a:=expected.GetString().Trim(),
                         b:="N/A",
                         ComparisonType) Then
            Return
        End If
        If expected.ValueKind <> actual.ValueKind Then
            differences.Add(item:=$"{path}: {expected.ValueKind} <> {actual.ValueKind}")
            Return
        End If
        Select Case expected.ValueKind
            Case JsonValueKind.Object
                Dim expectedProperties As JsonProperty() = expected.EnumerateObject().ToArray()
                Dim actualProperties As JsonProperty() = actual.EnumerateObject().ToArray()
                If expectedProperties.Length <> actualProperties.Length Then
                    differences.Add(item:=$"{path}: property counts differ")
                End If
                For Each propertyValue As JsonProperty In expectedProperties
                    Dim actualValue As JsonElement
                    If actual.TryGetProperty(propertyName:=propertyValue.Name, value:=actualValue) Then
                        CompareElements(expected:=propertyValue.Value,
                                        actual:=actualValue,
                                        path:=$"{path}.{propertyValue.Name}",
                                        differences)
                    Else
                        differences.Add(item:=$"{path}.{propertyValue.Name}: missing property")
                    End If
                Next
            Case JsonValueKind.Array
                If expected.GetArrayLength() <> actual.GetArrayLength() Then
                    differences.Add(item:=$"{path}: counts {expected.GetArrayLength()} <> {actual.GetArrayLength()}")
                End If
                For index As Integer = 0 To Math.Min(expected.GetArrayLength(),
                                                     actual.GetArrayLength()) - 1
                    CompareElements(expected:=expected(index),
                                    actual:=actual(index),
                                    path:=$"{path}[{index}]",
                                    differences)
                Next
            Case JsonValueKind.String
                Dim expectedText As String = expected.GetString().Trim()
                Dim formatted As String = Nothing
                If TryFormatRecordedPdfTime(path, value:=expectedText, formatted) Then
                    expectedText = formatted
                End If
                If Not String.Equals(a:=expectedText,
                                     b:=actual.GetString().Trim(),
                                     ComparisonType) Then
                    differences.Add(item:=$"{path}: {expected.GetString()} <> {actual.GetString()}")
                End If
            Case Else
                If expected.GetRawText() <> actual.GetRawText() Then
                    differences.Add(item:=$"{path}: {expected.GetRawText()} <> {actual.GetRawText()}")
                End If
        End Select
    End Sub

    <Fact>
    Public Sub GeometricLinesUseVisualOrderAndSeparateColumns()
        Dim filePath As String = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdf")
        Try
            Using builder As New PdfDocumentBuilder()
                Dim font As PdfDocumentBuilder.AddedFont = builder.AddStandard14Font(type:=Standard14Font.Helvetica)
                Dim page As PdfPageBuilder = builder.AddPage(width:=600, height:=800)
                page.AddText(text:="Value",
                             fontSize:=12,
                             position:=New PdfPoint(x:=220, y:=700),
                             font)
                page.AddText(text:="Next line",
                             fontSize:=12,
                             position:=New PdfPoint(x:=40, y:=680),
                             font)
                page.AddText(text:="First label",
                             fontSize:=12,
                             position:=New PdfPoint(x:=40, y:=700),
                             font)
                Dim secondPage As PdfPageBuilder = builder.AddPage(width:=600, height:=800)
                secondPage.AddText(text:="Second page",
                                   fontSize:=12,
                                   position:=New PdfPoint(x:=40, y:=700),
                                   font)
                File.WriteAllBytes(path:=filePath, bytes:=builder.Build())
            End Using

            Dim text As String = ExtractPdfPigLayoutText(filePath,
                                                         startPageNumber:=0,
                                                         endPageNumber:=0)
            Dim second As String = ExtractPdfPigLayoutText(filePath,
                                                           startPageNumber:=1,
                                                           endPageNumber:=1)
            Dim both As String = ExtractPdfPigLayoutText(filePath,
                                                         startPageNumber:=0,
                                                         endPageNumber:=1)
            Assert.Equal(expected:=$"First label  Value{vbLf}Next line{vbLf}",
                         actual:=text)
            Assert.Equal(expected:=$"Second page{vbLf}",
                         actual:=second)
            Assert.Equal(expected:=$"{text}{second}",
                         actual:=both)
            Assert.Throws(Of ArgumentOutOfRangeException)(
                testCode:=Sub() ExtractPdfPigLayoutText(filePath,
                                                        startPageNumber:=-1,
                                                        endPageNumber:=0))
            Assert.Throws(Of ArgumentOutOfRangeException)(
                testCode:=Sub() ExtractPdfPigLayoutText(filePath,
                                                        startPageNumber:=1,
                                                        endPageNumber:=0))
            Assert.Throws(Of ArgumentOutOfRangeException)(
                testCode:=Sub() ExtractPdfPigLayoutText(filePath,
                                                        startPageNumber:=0,
                                                        endPageNumber:=2))
        Finally
            If File.Exists(path:=filePath) Then File.Delete(path:=filePath)
        End Try
    End Sub

    <Theory>
    <InlineData("$.LowAlerts.LowAlert[0].Start", """00:00:00""", """0:00""", True)>
    <InlineData("$.LowAlerts.LowAlert[0].End", """12:00 AM""", """0:00""", True)>
    <InlineData("$.HighAlerts.HighAlert[0].SnoozeTime", """2:00 hours""", """2:00""", True)>
    <InlineData("$.HighAlerts.HighAlert[1].Start", """N/A""", "null", True)>
    <InlineData("$.LowAlerts.LowAlert[0].Start", """00:00:00""", """00:00:00""", False)>
    <InlineData("$.LowAlerts.LowAlert[0].End", "null", """0:00""", False)>
    <InlineData("$.Utilities.BackLightTimeout", """00:00:15""", """0:00""", False)>
    Public Sub SnapshotComparisonHandlesOnlyEquivalentPdfTimes(path As String,
                                                               expectedJson As String,
                                                               actualJson As String,
                                                               matches As Boolean)
        Dim differences As New List(Of String)()
        CompareElements(expected:=expectedJson.ParseJsonElement(),
                        actual:=actualJson.ParseJsonElement(),
                        path,
                        differences)

        differences.Should().HaveCount(expected:=If(matches, 0, 1))
    End Sub

End Class
