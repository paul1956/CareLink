' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO

Friend Module PdfPigFlexPrototype

    ''' <summary>
    '''  Parses a Flex fixture using the experimental PdfPig visual-line extractor.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <returns>The parsed settings record.</returns>
    ''' <remarks>
    '''  <para>
    '''   This prototype is for reader-parity testing only. It does not validate every required setting
    '''   and must not be used to produce pump setup instructions.
    '''  </para>
    ''' </remarks>
    Friend Function ParsePdfPigFlexPrototype(filePath As String) As PdfSettingsRecord
        Dim pageText As String = ExtractPdfPigLayoutText(filePath, startPageNumber:=0, endPageNumber:=1)
        If Not pageText.Contains(value:="MiniMed Flex", ComparisonType) Then
            Throw New InvalidDataException(message:="The PDF is not a supported Flex report.")
        End If
        Dim device As PdfDeviceInfo = GetDeviceFamilyAndModel(pageText)
        If String.IsNullOrWhiteSpace(value:=device.Model) OrElse
           Not device.Family.StartsWith(value:="MiniMed Flex", ComparisonType) Then
            Throw New InvalidDataException(message:="The Flex report's device information was not found.")
        End If

        Dim record As New PdfSettingsRecord With {
            .DeviceFamily = device.Family,
            .DeviceModel = device.Model}
        ParseFlex(record, pageText:=pageText)
        If Not record.IsValid OrElse String.IsNullOrWhiteSpace(value:=record.UserName) Then
            Const message As String =
                "The Flex report could not be parsed by the PdfPig prototype."
            Throw New InvalidDataException(message)
        End If
        Return record
    End Function

End Module
