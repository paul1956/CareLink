' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices

Public Module DictionaryExtensions

    Private Function IsCaseInsensitiveComparer(comparer As IEqualityComparer(Of String)) As Boolean
        Return comparer IsNot Nothing AndAlso
            (Equals(comparer, StringComparer.OrdinalIgnoreCase) OrElse
             Equals(comparer, StringComparer.InvariantCultureIgnoreCase) OrElse
             Equals(comparer, StringComparer.CurrentCultureIgnoreCase))
    End Function

    ''' <summary>
    '''  Clones a <see cref="Dictionary(Of String, T)"/> to a new instance.
    '''  This is useful when you want to create a copy of the dictionary
    '''  without modifying the original.
    ''' </summary>
    ''' <typeparam name="T">The type of the values in the dictionary.</typeparam>
    ''' <param name="dictionary">The dictionary to clone.</param>
    ''' <returns>
    '''  A new instance of <see cref="Dictionary(Of String, T)"/> with
    '''  the same key-value pairs.
    ''' </returns>
    <Extension>
    Public Function Clone(Of T)(dictionary As Dictionary(Of String, T)) As Dictionary(Of String, T)
        ArgumentNullException.ThrowIfNull(argument:=dictionary)

        ' Preserve a case-insensitive comparer if the source dictionary is case-insensitive;
        ' otherwise create a case-insensitive clone using OrdinalIgnoreCase.
        Dim comparer As IEqualityComparer(Of String) = dictionary.Comparer
        If Not IsCaseInsensitiveComparer(dictionary.Comparer) Then
            comparer = dictionary.Comparer
        End If

        Return New Dictionary(Of String, T)(dictionary, dictionary.Comparer)
    End Function

    ''' <summary>
    '''  Sorts a <see cref="Dictionary(Of String, T)"/> by its keys.
    '''  This is useful when you want to ensure the keys are in sorted order.
    ''' </summary>
    ''' <typeparam name="T">The type of the values in the dictionary.</typeparam>
    ''' <param name="dic">The dictionary to sort.</param>
    ''' <returns>A <see cref="Dictionary(Of String, T)"/> sorted by keys.</returns>
    <Extension>
    Public Function Sort(Of T)(dic As Dictionary(Of String, T)) As Dictionary(Of String, T)
        Dim sortDic As New SortedDictionary(Of String, T)
        For Each kvp As KeyValuePair(Of String, T) In dic
            sortDic.Add(kvp.Key, kvp.Value)
        Next

        Dim keySelector As Func(Of KeyValuePair(Of String, T), String) =
            AddressOf DictionaryKey(Of String, T)

        Dim elementSelector As Func(Of KeyValuePair(Of String, T), T) =
            Function(p As KeyValuePair(Of String, T)) As T
                Return p.Value
            End Function

        Return (From x In sortDic Select x).ToDictionary(keySelector, elementSelector)
    End Function

End Module
