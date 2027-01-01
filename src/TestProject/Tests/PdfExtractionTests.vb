' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports UglyToad.PdfPig.Core
Imports UglyToad.PdfPig.Fonts.Standard14Fonts
Imports UglyToad.PdfPig.Writer
Imports Xunit

Public Class PdfExtractionTests

    <Fact>
    Public Sub MissingFixtureDirectoriesAndPatternsYieldASkippableRow()
        Dim missingDirectory As String = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())
        Dim missingRows As Object()() =
            GetPdfFixtureRows(directoryPath:=missingDirectory, searchPattern:="test*.pdf").ToArray()
        Dim emptyRows As Object()() = GetPdfFixtureRows(directoryPath:=Path.GetTempPath(),
                                                        searchPattern:=$"{Guid.NewGuid():N}*.pdf").ToArray()
        Assert.Single(collection:=missingRows)
        Assert.Single(collection:=emptyRows)
        Assert.Null([object]:=missingRows(0)(0))
        Assert.Null([object]:=emptyRows(0)(0))
    End Sub

    <Fact>
    Public Sub NumberedFixturesAreEnumeratedAndPresentFilesAreNotSkipped()
        Dim directoryPath As String = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())
        Dim legacy As String = Path.Combine(directoryPath, "Test01.pdf")
        Dim flex1 As String = Path.Combine(directoryPath, "TestDataV201.pdf")
        Dim flex2 As String = Path.Combine(directoryPath, "TestDataV202.pdf")
        Directory.CreateDirectory(path:=directoryPath)
        Try
            File.WriteAllText(path:=legacy, contents:="not a PDF")
            File.WriteAllText(path:=flex1, contents:="not a PDF")
            File.WriteAllText(path:=flex2, contents:="not a PDF")

            Dim selector As Func(Of Object(), String) =
                Function(row As Object())
                    Return DirectCast(row(0), String)
                End Function

            Dim allFiles As String() =
                GetPdfFixtureRows(directoryPath, searchPattern:="test*.pdf").Select(selector).ToArray()
            Dim flexFiles As String() =
                GetPdfFixtureRows(directoryPath, searchPattern:="testDataV2*.pdf").Select(selector).ToArray()
            Assert.Equal(expected:={legacy, flex1, flex2},
                         actual:=allFiles)
            Assert.Equal(expected:={flex1, flex2},
                         actual:=flexFiles)
            RequirePdfFixture(filePath:=flex1)
        Finally
            If File.Exists(path:=legacy) Then File.Delete(path:=legacy)
            If File.Exists(path:=flex1) Then File.Delete(path:=flex1)
            If File.Exists(path:=flex2) Then File.Delete(path:=flex2)
            Directory.Delete(path:=directoryPath)
        End Try
    End Sub

    <Fact>
    Public Sub PageRangesPreserveTextOrderAndColumnSeparators()
        Dim filePath As String = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdf")
        Try
            Using builder As New PdfDocumentBuilder()
                Dim font As PdfDocumentBuilder.AddedFont = builder.AddStandard14Font(type:=Standard14Font.Helvetica)
                Dim firstPage As PdfPageBuilder = builder.AddPage(width:=600, height:=800)
                firstPage.AddText(text:="First page",
                                  fontSize:=12,
                                  position:=New PdfPoint(x:=40, y:=700),
                                  font)
                firstPage.AddText(text:="Label",
                                  fontSize:=12,
                                  position:=New PdfPoint(x:=40, y:=680),
                                  font)
                firstPage.AddText(text:="Value",
                                  fontSize:=12,
                                  position:=New PdfPoint(x:=220, y:=680),
                                  font)
                Dim secondPage As PdfPageBuilder = builder.AddPage(width:=600, height:=800)
                secondPage.AddText(text:="Second page",
                                   fontSize:=12,
                                   position:=New PdfPoint(x:=40, y:=700),
                                   font)
                File.WriteAllBytes(path:=filePath, bytes:=builder.Build())
            End Using

            Dim first As String =
                ExtractPdfPigLayoutText(filePath, startPageNumber:=0, endPageNumber:=0)
            Dim second As String =
                ExtractPdfPigLayoutText(filePath, startPageNumber:=1, endPageNumber:=1)
            Dim both As String =
                ExtractPdfPigLayoutText(filePath, startPageNumber:=0, endPageNumber:=1)
            Assert.Contains(expectedSubstring:="First page",
                            actualString:=first)
            Assert.Contains(expectedSubstring:="Label  Value",
                            actualString:=first)
            Assert.True(condition:=first.IndexOf(value:="First page", ComparisonType) <
                                  first.IndexOf(value:="Label  Value", ComparisonType))
            Assert.DoesNotContain(expectedSubstring:="Second page",
                                  actualString:=first)
            Assert.Contains(expectedSubstring:="Second page",
                            actualString:=second)
            Assert.DoesNotContain(expectedSubstring:="First page",
                                  actualString:=second)
            Assert.Equal(expected:=$"{first}{second}",
                         actual:=both)
        Finally
            If File.Exists(path:=filePath) Then File.Delete(path:=filePath)
        End Try
    End Sub

End Class
