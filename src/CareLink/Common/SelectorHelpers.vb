' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports UglyToad.PdfPig.Content

''' <summary>
'''  Provides reusable selectors for common projections.
''' </summary>
Public Module SelectorHelpers

    ''' <summary>
    '''  Selects the key of a key-value pair.
    ''' </summary>
    ''' <typeparam name="TKey">The key type.</typeparam>
    ''' <typeparam name="TValue">The value type.</typeparam>
    ''' <param name="pair">The pair whose key is selected.</param>
    ''' <returns>The key of <paramref name="pair"/>.</returns>
    Public Function DictionaryKey(Of TKey, TValue)(pair As KeyValuePair(Of TKey, TValue)) As TKey
        Return pair.Key
    End Function

    ''' <summary>
    '''  Selects the left PDF coordinate of a word's bounding box.
    ''' </summary>
    ''' <param name="word">The PDF word to project.</param>
    ''' <returns>The left coordinate of <paramref name="word"/>.</returns>
    Public Function PdfWordLeft(word As Word) As Double
        Return word.BoundingBox.Left
    End Function

End Module
