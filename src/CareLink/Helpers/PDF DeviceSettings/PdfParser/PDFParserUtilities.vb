' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Runtime.CompilerServices

''' <summary>
'''  Provides utilities for parsing extracted PDF tables and text.
''' </summary>
Public Module PDFParserUtilities

    ''' <summary>
    '''  Extracts an <see langword="Integer"/> index from itemKey in the form
    '''  of "24 Hour Total({index})"
    ''' </summary>
    ''' <param name="itemKey"></param>
    ''' <returns>index</returns>
    Friend Function PdfExtractIndex(itemKey As String) As Integer
        Dim startIndex As Integer = itemKey.IndexOf(value:="("c) + 1
        Return CInt(itemKey.Substring(startIndex).Replace(oldValue:=")", newValue:=String.Empty))
    End Function

    ''' <summary>
    '''  Finds the first line in the provided list that contains the given search word
    '''  using the supplied string-comparison. Returns Nothing if not found.
    ''' </summary>
    <Extension>
    Friend Function PdfFindLineContaining(allTextLines As List(Of String), searchWord As String) As String
        If allTextLines Is Nothing OrElse String.IsNullOrEmpty(value:=searchWord) Then
            Return Nothing
        End If
        For Each line As String In allTextLines
            If line Is Nothing Then
                Continue For
            End If
            If line.Contains(value:=searchWord, ComparisonType) Then
                Return line
            End If
        Next
        Return Nothing
    End Function

    ''' <summary>
    ''' Finds the index of the first line in the provided list that contains the given search word
    ''' using the supplied string-comparison. Returns -1 if not found.
    ''' </summary>
    <Extension>
    Friend Function PdfFindLineIndexContaining(allLines As List(Of String), searchWord As String) As Integer
        If allLines Is Nothing OrElse String.IsNullOrEmpty(value:=searchWord) Then
            Return -1
        End If
        For index As Integer = 0 To allLines.Count - 1
            Dim line As String = allLines(index)
            If line Is Nothing Then Continue For
            If line.Contains(value:=searchWord, ComparisonType) Then
                Return index
            End If
        Next
        Return -1
    End Function

    <Extension>
    Friend Function PdfTableToStringTable(table As StringTable, tableHeader As String) As StringTable
        ArgumentNullException.ThrowIfNull(argument:=table)
        If Not table.IsValid OrElse table.Rows(index:=0).Columns.Count = 0 OrElse
           Not table.Rows(index:=0).Columns(index:=0).StartsWith(value:=tableHeader) Then

            Throw New InvalidDataException(message:=$"Expected table header: {tableHeader}.")
        End If
        Return table
    End Function

End Module
