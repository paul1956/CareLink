' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CareLink

Friend Module PdfBaselineSelectors

    Friend Function NormalizeBaselineCell(cell As String) As String
        Return String.Join(separator:=" ", value:=cell.Split(separator:=" "c, Options))
    End Function

End Module
