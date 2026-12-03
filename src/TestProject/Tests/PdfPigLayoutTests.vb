' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.Json
Imports CareLink
Imports UglyToad.PdfPig.Core
Imports UglyToad.PdfPig.Fonts.Standard14Fonts
Imports UglyToad.PdfPig.Writer
Imports Xunit

<Collection("Sequential")>
Public Class PdfPigLayoutTests

    Friend Shared Sub CompareElements(expected As JsonElement,
                                       actual As JsonElement,
                                       path As String,
                                       differences As List(Of String))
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
                If Not String.Equals(a:=expected.GetString().Trim(),
                                     b:=actual.GetString().Trim(),
                                     comparisonType:=StringComparison.Ordinal) Then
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

End Class
