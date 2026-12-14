' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports UglyToad.PdfPig.Core
Imports UglyToad.PdfPig.Fonts.Standard14Fonts
Imports UglyToad.PdfPig.Writer
Imports Xunit

Public Class PdfPigTextExtractorTests

    <Theory>
    <InlineData("Test01.pdf", "Pqxdr, Eynd", "MiniMed 780G", "MMT-1884")>
    <InlineData("Test02.pdf", "Cbpbb, Tmqhl", "MiniMed 780G", "MMT-1885")>
    <InlineData("Test03.pdf", "Mogkmhax, Liis", "MiniMed 740G", "MMT-1812")>
    <InlineData("Test04.pdf", "Hklp, Aitba", "MiniMed 780G", "MMT-1884")>
    <InlineData("Test05.pdf", "Ejjj, Gglxze", "MiniMed 780G", "MMT-1885")>
    <InlineData("Test06.pdf", "Qrennujf, Jygsn", "MiniMed 780G", "MMT-1886")>
    <InlineData("Test07.pdf", "Iybklnzqkx, Wzsbwi", "MiniMed 780G", "MMT-1886")>
    <InlineData("Test08.pdf", "Atjf, Qxelj", "MiniMed 780G", "MMT-1884")>
    <InlineData("Test09.pdf", "Mjrnj, Oloq", "MiniMed 780G", "MMT-1884")>
    <InlineData("Test10.pdf", "Mlgblhzu, Zvelo", "MiniMed 780G", "MMT-1886")>
    <InlineData("TestDataV201.pdf", "NWI147, 693587597", "MiniMed Flex 2", "MMT-8162")>
    <InlineData("TestDataV202.pdf", "UJZ060, 093849372", "MiniMed Flex 2", "MMT-8162")>
    Public Sub ApprovedFixturesPreserveHeaderText(fileName As String,
                                                  reportName As String,
                                                  family As String,
                                                  model As String)
        Dim filePath As String = GetPdfFixturePath(fileName)
        RequirePdfFixture(filePath)

        Dim pigText As String =
            ExtractPdfPigLayoutText(filePath,
                                    startPageNumber:=0,
                                    endPageNumber:=1)
        Assert.Contains(expectedSubstring:=reportName,
                        actualString:=pigText)
        Assert.Contains(expectedSubstring:="Device Settings (1 of 2)",
                        actualString:=pigText)
        Assert.Contains(expectedSubstring:="Device Settings (2 of 2)",
                        actualString:=pigText)
        Dim pigDevice As PdfDeviceInfo = GetDeviceFamilyAndModel(pageText:=pigText)
        Assert.Equal(expected:=family,
                     actual:=pigDevice.Family)
        Assert.Equal(expected:=model,
                     actual:=pigDevice.Model)
    End Sub

    <Fact>
    Public Sub DeviceHeaderCanUseSeparateModelLine()
        Dim text As String = "Data source(s) - MiniMed Flex 2 (pump)" & vbLf &
                             "MMT-8162  MiniMed Flex 2  Example"
        Dim info As PdfDeviceInfo = GetDeviceFamilyAndModel(pageText:=text)
        info.Family.Should().Be(expected:="MiniMed Flex 2")
        info.Model.Should().Be(expected:="MMT-8162")
    End Sub

    <Fact>
    Public Sub DeviceHeaderRejectsAmbiguousSeparateModels()
        Dim text As String =
            "Data source(s) - MiniMed Flex 2 (pump)" & vbLf &
            "MMT-8162  MiniMed Flex 2" & vbLf & "MMT-8163  MiniMed Flex 2"
        Dim info As PdfDeviceInfo = GetDeviceFamilyAndModel(pageText:=text)
        info.Model.Should().BeNullOrEmpty()
    End Sub

    <Fact>
    Public Sub InvalidPathsAndRangesFailExplicitly()
        Dim missing As String =
            Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdf")

        Assert.Throws(Of ArgumentException)(
            testCode:=Sub()
                          ExtractPdfPigLayoutText(filePath:=" ",
                                                  startPageNumber:=0,
                                                  endPageNumber:=0)
                      End Sub)
        Assert.Throws(Of ArgumentOutOfRangeException)(
            testCode:=Sub()
                          ExtractPdfPigLayoutText(filePath:=missing,
                                                  startPageNumber:=-1,
                                                  endPageNumber:=0)
                      End Sub)
        Assert.Throws(Of ArgumentOutOfRangeException)(
            testCode:=Sub()
                          ExtractPdfPigLayoutText(filePath:=missing,
                                                  startPageNumber:=1,
                                                  endPageNumber:=0)
                      End Sub)
        Assert.Throws(Of FileNotFoundException)(
            testCode:=Sub()
                          ExtractPdfPigLayoutText(filePath:=missing,
                                                  startPageNumber:=0,
                                                  endPageNumber:=0)
                      End Sub)
    End Sub

    <Fact>
    Public Sub PageRangesAreInclusiveAndPreservePageOrder()
        Dim path As String =
          IO.Path.Combine(IO.Path.GetTempPath(), $"{Guid.NewGuid():N}.pdf")
        Try
            Using builder As New PdfDocumentBuilder()
                Dim font As PdfDocumentBuilder.AddedFont =
                    builder.AddStandard14Font(type:=Standard14Font.Helvetica)

                Dim firstPage As PdfPageBuilder = builder.AddPage(width:=600, height:=800)
                firstPage.AddText(text:="First page",
                                  fontSize:=12,
                                  position:=New PdfPoint(x:=40, y:=700),
                                  font)
                Dim secondPage As PdfPageBuilder = builder.AddPage(width:=600, height:=800)
                secondPage.AddText(text:="Second page",
                                   fontSize:=12,
                                   position:=New PdfPoint(x:=40, y:=700),
                                   font)
                File.WriteAllBytes(path, bytes:=builder.Build())
            End Using

            Dim first As String = ExtractPdfPigLayoutText(filePath:=path,
                                                          startPageNumber:=0,
                                                          endPageNumber:=0)
            Dim second As String = ExtractPdfPigLayoutText(filePath:=path,
                                                           startPageNumber:=1,
                                                           endPageNumber:=1)
            Dim both As String = ExtractPdfPigLayoutText(filePath:=path,
                                                         startPageNumber:=0,
                                                         endPageNumber:=1)
            Assert.Contains(expectedSubstring:="First page",
                            actualString:=first)
            Assert.DoesNotContain(expectedSubstring:="Second page",
                                  actualString:=first)
            Assert.Contains(expectedSubstring:="Second page",
                            actualString:=second)
            Assert.DoesNotContain(expectedSubstring:="First page",
                                  actualString:=second)
            Assert.Equal(expected:=$"{first}{second}",
                         actual:=both)
            Dim testCode As Action =
                Sub()
                    ExtractPdfPigLayoutText(filePath:=path,
                                            startPageNumber:=0,
                                            endPageNumber:=2)
                End Sub
            Assert.Throws(Of ArgumentOutOfRangeException)(testCode)
        Finally
            If File.Exists(path) Then
                File.Delete(path)
            End If
        End Try
    End Sub

End Class
