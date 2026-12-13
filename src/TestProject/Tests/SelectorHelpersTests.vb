' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CareLink
Imports UglyToad.PdfPig
Imports UglyToad.PdfPig.Content
Imports UglyToad.PdfPig.Core
Imports UglyToad.PdfPig.Fonts.Standard14Fonts
Imports UglyToad.PdfPig.Writer
Imports Xunit

Public Class SelectorHelpersTests

    <Fact>
    Public Sub DictionaryKeyProjectsKeysForDifferentTypes()
        Dim entries As KeyValuePair(Of Integer, String)() = {
            New KeyValuePair(Of Integer, String)(key:=42, value:="first"),
            New KeyValuePair(Of Integer, String)(key:=-3, value:=Nothing)}
        Dim keys As Integer() = entries.Select(selector:=AddressOf DictionaryKey(Of Integer, String)).ToArray()
        Assert.Equal(expected:={42, -3},
                     actual:=keys)

        Dim pair As New KeyValuePair(Of String, Integer)(key:=Nothing, value:=7)
        Assert.Null([object]:=DictionaryKey(pair))
    End Sub

    <Fact>
    Public Sub PdfWordLeftOrdersWordsByTheirPdfPosition()
        Using builder As New PdfDocumentBuilder()
            Dim font As PdfDocumentBuilder.AddedFont = builder.AddStandard14Font(type:=Standard14Font.Helvetica)
            Dim page As PdfPageBuilder = builder.AddPage(width:=400, height:=400)
            page.AddText(text:="right", fontSize:=12, position:=New PdfPoint(x:=200, y:=300), font)
            page.AddText(text:="left", fontSize:=12, position:=New PdfPoint(x:=20, y:=300), font)
            Using document As PdfDocument = PdfDocument.Open(fileBytes:=builder.Build())
                Dim words As List(Of Word) = document.GetPage(pageNumber:=1).GetWords().ToList()
                Dim ordered As Word() = words.OrderBy(keySelector:=AddressOf PdfWordLeft).ToArray()
                Assert.Equal(expected:=2,
                             actual:=ordered.Length)
                Assert.Equal(expected:="left",
                             actual:=ordered(0).Text)
                Assert.Equal(expected:="right",
                             actual:=ordered(1).Text)
                Assert.InRange(actual:=PdfWordLeft(word:=ordered(0)),
                               low:=19.0,
                               high:=25.0)
                Assert.InRange(actual:=PdfWordLeft(word:=ordered(1)),
                               low:=199.0,
                               high:=205.0)
            End Using
        End Using
    End Sub

    <Theory>
    <InlineData("  a   b  ", "a b")>
    <InlineData("   ", "")>
    <InlineData("", "")>
    <InlineData("a" & vbTab & "b  c", "a" & vbTab & "b c")>
    Public Sub NormalizeBaselineCellOnlyCollapsesSpaces(input As String, expected As String)
        Assert.Equal(expected,
                     actual:=NormalizeBaselineCell(cell:=input))
    End Sub

End Class
