' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class LegacyPdfTests

    Public Shared ReadOnly Property PdfFiles As IEnumerable(Of Object())
        Get
            Dim rows As IEnumerable(Of Object()) = GetPdfFixtureRowsFromFixtureDirectories(searchPattern:="test??.pdf")
            Dim predicate As Func(Of Object(), Boolean) =
                Function(row As Object()) As Boolean
                    Dim path As String = DirectCast(row(0), String)
                    If String.IsNullOrEmpty(value:=path) Then
                        Return True
                    End If
                    Dim pageText As String =
                        ExtractPdfPigLayoutText(filePath:=path,
                                                startPageNumber:=0,
                                                endPageNumber:=1)
                    Return Not pageText.Contains(value:="MiniMed Flex", ComparisonType)
                End Function
            Return rows.Where(predicate)
        End Get
    End Property

    <Theory>
    <MemberData(NameOf(PdfFiles))>
    Public Sub LegacyParserParsesFiles(pdfFilePath As String)
        RequirePdfFixture(filePath:=pdfFilePath)
        File.Exists(path:=pdfFilePath).Should().BeTrue(because:=$"The file {pdfFilePath} should exist in a PDF fixture directory.")

        Dim record As New PdfSettingsRecord()
        Dim pageText As String = ExtractPdfPigLayoutText(filePath:=pdfFilePath, startPageNumber:=0, endPageNumber:=1)
        Dim tables As Dictionary(Of String, StringTable) = ExtractPdfPigLegacyTables(filePath:=pdfFilePath)
        Using patient As New TestPatientScope(modelNumber:="MMT-1884")
            ParseLegacyTables(record, tables, pageText, strictErrors:=True)
        End Using

        ' Basic assertions to ensure parser produced a usable record
        Dim pdfPath As String = Path.GetFileName(path:=pdfFilePath)
        Dim because As String
        because = $"After legacy parsing of {pdfPath} Record should not be null."
        record.Should() _
              .NotBeNull(because)
        record.IsValid.Should() _
                      .BeTrue(because:=$"After legacy PDF {pdfPath} Record should be marked valid")

        because = $"After legacy PDF {pdfPath}, Low Alerts section should be present"
        record.LowAlerts.Should().NotBeNull(because)

        because = $"After legacy PDF {pdfPath}, Low Alerts section should be present"
        record.HighAlerts.Should().NotBeNull(because)

        ' 8 has no low
        If pdfFilePath.EndsWith(value:="test08.pdf", ComparisonType) Then
            because = $"After legacy PDF {pdfPath}, Low Alerts.LowAlert section should not have entries"
            record.LowAlerts.LowAlert.Count.Should().Be(expected:=0, because)
        Else
            because = $"After legacy PDF {pdfPath}, Low Alerts.LowAlert section should have entries"
            record.LowAlerts.LowAlert.Count.Should().NotBe(unexpected:=0, because)
        End If

        ' 6, 8, 10 has no high
        If pdfFilePath.EndsWith(value:="test06.pdf", ComparisonType) OrElse
            pdfFilePath.EndsWith(value:="test08.pdf", ComparisonType) OrElse
            pdfFilePath.EndsWith(value:="test10.pdf", ComparisonType) Then
            because = $"After legacy PDF {pdfPath}, High Alerts section should should not have entries"
            record.HighAlerts.HighAlert.Count.Should().Be(expected:=0, because)
        Else
            because = $"After legacy PDF {pdfPath}, High Alerts section should should have entries"
            record.HighAlerts.HighAlert.Count.Should().NotBe(unexpected:=0, because)
        End If

        because = $"After legacy PDF {pdfPath}, Bolus Increment section be > 0"
        record.Bolus.EasyBolus.BolusIncrement.Should().NotBe(unexpected:=0, because:=because)

        because = $"After legacy PDF {pdfPath}, Bolus section should be present"
        record.Bolus.DeviceCarbohydrateRatios.Should().NotBeNull(because:=because)

        because = $"After legacy PDF {pdfPath}, DeviceCarbohydrateRatios(0) must be present"
        record.Bolus.DeviceCarbohydrateRatios(index:=0).Time.Should.Be(expected:=New TimeOnly(ticks:=0), because)

        If record.Bolus.DeviceCarbohydrateRatios.Count > 1 Then
            because = $"After legacy PDF {pdfPath}, DeviceCarbohydrateRatios(1) must not start at midnight"
            record.Bolus.DeviceCarbohydrateRatios(index:=1).Time.Should _
                        .NotBe(unexpected:=New TimeOnly(ticks:=0), because)
        End If

        because = $"After legacy PDF {pdfPath}, Blood Glucose Target section should be present"
        record.Bolus.BloodGlucoseTarget.Should().NotBeNull(because)

        because = $"After legacy PDF {pdfPath}, Blood Glucose Target(0) must be present and start at midnight"
        record.Bolus.BloodGlucoseTarget(index:=0).Time.Should.Be(expected:=New TimeOnly(ticks:=0), because)

        because = $"After legacy PDF {pdfPath}, Blood Glucose Target(0).Low must be valid single"
        record.Bolus.BloodGlucoseTarget(index:=0).Low.Should.NotBeNaN(because)

        because = $"After legacy PDF {pdfPath}, Blood Glucose Target(0).High must be valid single"
        record.Bolus.BloodGlucoseTarget(index:=0).High.Should.NotBeNaN(because)

        If record.Bolus.BloodGlucoseTarget.Count > 1 Then
            because = $"After legacy PDF {pdfPath}, Blood Glucose Target(1) must not start at midnight"
            record.Bolus.BloodGlucoseTarget(index:=1).Time.Should _
                        .NotBe(unexpected:=New TimeOnly(ticks:=0), because)
        End If

        because = $"After legacy PDF {pdfPath}, Basal section should be present"
        record.Basal.Should() _
                     .NotBeNull(because)
        Dim expected As IEnumerable(Of String) =
            {"Basal 1", "Basal 2", "Basal 3", "Basal 4",
             "Basal 5", "Workday", "Day Off", "Sick Day"}
        Assert.Equal(expected,
                     actual:=record.Basal.NamedBasal.Keys)

        Dim filter As Predicate(Of NamedBasalRecord) =
            Function(pattern As NamedBasalRecord)
                Return pattern.Active AndAlso pattern.IsValid
            End Function
        Assert.Contains(collection:=record.Basal.NamedBasal.Values,
                        filter)

        because = $"After legacy PDF {pdfPath}, Bolus section should be present"
        record.Bolus.Should().NotBeNull(because)

        If record.Bolus.EasyBolus IsNot Nothing Then
            because = $"After legacy PDF {pdfPath}, Bolus Increment section be > 0"
            record.Bolus.EasyBolus.BolusIncrement.Should().NotBe(unexpected:=0, because)
        End If

    End Sub

    <Fact>
    Public Sub LegacyParserRejectsMissingActiveBasal()
        Dim filePath As String = GetPdfFixturePath("Test03.pdf")
        RequirePdfFixture(filePath)
        Dim pageText As String =
                ExtractPdfPigLayoutText(filePath,
                                        startPageNumber:=0,
                                        endPageNumber:=1).Replace(oldValue:="(active)",
                                                                  newValue:=String.Empty,
                                                                  ComparisonType)
        Dim tables As Dictionary(Of String, StringTable) =
            ExtractPdfPigLegacyTables(filePath)

        Dim record As New PdfSettingsRecord()
        Using patient As New TestPatientScope(modelNumber:="MMT-1812")
            Dim testCode As Action =
                Sub()
                    ParseLegacyTables(record,
                                      tables,
                                      pageText,
                                      strictErrors:=True)
                End Sub
            Assert.Throws(Of InvalidDataException)(testCode)
        End Using
        Assert.False(condition:=record.IsValid)
    End Sub

End Class
