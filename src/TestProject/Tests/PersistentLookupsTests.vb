' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.IO
Imports CareLink
Imports Xunit

<Collection("Sequential")>
Public Class PersistentLookupsTests
    Implements IDisposable

    Private ReadOnly _folder As String =
        Path.Combine(Path.GetTempPath(), $"CareLinkLookups-{Guid.NewGuid()}")

    Private Function CreateLookups() As PersistentLookups
        Return New PersistentLookups(folder:=_folder)
    End Function

    <Fact>
    Public Sub BuiltInLookups_DistinguishFamiliesAndNormalizeFlexKeys()
        Directory.CreateDirectory(path:=_folder)
        File.WriteAllText(path:=Path.Combine(_folder, "LegacyErrors.json"), contents:="{""1"":""legacy one""}")
        Dim lookups As PersistentLookups = Me.CreateLookups()
        Dim savedCulture As CultureInfo = CultureInfo.CurrentCulture
        Try
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name:="fr-FR")
            Assert.Equal(expected:="legacy one",
                         actual:=lookups.ErrorLookup(faultId:="1").Message)
            Assert.Contains(expectedSubstring:="Urgent low sensor glucose",
                            actualString:=lookups.ErrorLookup(faultId:="1.0").Message)
            Assert.Contains(expectedSubstring:="Urgent low sensor glucose",
                            actualString:=lookups.ErrorLookup(faultId:="1.000").Message)
            Assert.Equal(expected:="legacy one",
                         actual:=Me.CreateLookups().ErrorLookup(faultId:="1").Message)
            Assert.NotNull([object]:=lookups.ErrorLookup(faultId:="1.0500"))
            Assert.Contains(expectedSubstring:="Pump Error",
                            actualString:=lookups.ErrorLookup(faultId:="2").Message)
            Assert.Contains(expectedSubstring:="Reservoir Low",
                            actualString:=lookups.ErrorLookup(faultId:="2.5").Message)
        Finally
            CultureInfo.CurrentCulture = savedCulture
        End Try
    End Sub

    <Fact>
    Public Sub BuiltInLookups_InitializeTemplatesAndPlaceholders()
        Dim lookups As PersistentLookups = Me.CreateLookups()
        Dim legacy As PersistentLookups.NotificationTemplate = lookups.ErrorLookup(faultId:="51")
        Dim flex As PersistentLookups.NotificationTemplate = lookups.ErrorLookup(faultId:="2.5")

        Assert.Contains(expected:="deliveredAmount", collection:=legacy.Placeholders)
        Assert.Contains(expected:="unitsRemaining", collection:=flex.Placeholders)
    End Sub

    <Fact>
    Public Sub UnknownFault_DoesNotCreateUserLookup()
        Dim lookups As PersistentLookups = Me.CreateLookups()
        Assert.Null([object]:=lookups.ErrorLookup(faultId:="9000"))
        Assert.False(condition:=File.Exists(path:=Path.Combine(_folder, "LegacyErrors.json")))
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
        If Directory.Exists(path:=_folder) Then
            For Each name As String In New String() {"FlexErrors.json",
                                                     "LegacyErrors.json",
                                                     "FlexErrors.json.tmp",
                                                     "LegacyErrors.json.tmp"}
                Dim filePath As String = Path.Combine(_folder, name)
                If File.Exists(path:=filePath) Then
                    File.Delete(path:=filePath)
                End If
            Next
            Directory.Delete(path:=_folder)
        End If
        GC.SuppressFinalize(obj:=Me)
    End Sub

    <Fact>
    Public Sub DuplicateNormalizedKeys_AreRejected()
        Directory.CreateDirectory(path:=_folder)
        File.WriteAllText(path:=Path.Combine(_folder, "FlexErrors.json"),
                          contents:="{""1.05"":""a"",""1.050"":""b""}")
        Dim testCode As Func(Of Object) =
            Function()
                Return Me.CreateLookups()
            End Function
        Assert.Throws(Of InvalidDataException)(testCode)
    End Sub

    <Fact>
    Public Sub Merge_UsesCurrentValuesAndKeepsUnknownOrMissingPlaceholders()
        Directory.CreateDirectory(path:=_folder)
        File.WriteAllText(path:=Path.Combine(_folder, "LegacyErrors.json"),
                          contents:="{""9000"":""(deliveredAmount) (futureValue) (unitsRemaining)""}")
        Dim lookups As PersistentLookups = Me.CreateLookups()
        Dim message As String = Nothing
        Dim data As New Dictionary(Of String, String)(Comparer) From {
            {"AdditionalInfo", "{""deliveredAmount"":""1.2""}"}}

        Assert.True(condition:=TranslateNotificationMessageId(jsonDictionary:=data,
                                                              faultId:="9000",
                                                              message,
                                                              lookups))
        Assert.Equal(expected:="1.2 (futureValue) (unitsRemaining)",
                     actual:=message)
        data(key:="AdditionalInfo") = "{""deliveredAmount"":""2.4"",""unitsRemaining"":""10""}"
        Assert.True(condition:=TranslateNotificationMessageId(jsonDictionary:=data,
                                                              faultId:="9000",
                                                              message,
                                                              lookups))
        Assert.Equal(expected:="2.4 (futureValue) 10",
                     actual:=message)
        data.Remove(key:="AdditionalInfo")
        data.Add(key:="AdditionalInfo:deliveredAmount",
                 value:="(unitsRemaining)")
        data.Add(key:="AdditionalInfo:unitsRemaining",
                 value:="12")
        Assert.True(condition:=TranslateNotificationMessageId(jsonDictionary:=data,
                                                              faultId:="9000",
                                                              message,
                                                              lookups))
        Assert.Equal(expected:="(unitsRemaining) (futureValue) 12",
                     actual:=message)
    End Sub

    <Fact>
    Public Sub Translate_UnknownAndNonnumericIds_ReturnFalse()
        Dim lookups As PersistentLookups = Me.CreateLookups()
        Dim data As New Dictionary(Of String, String)()
        Dim message As String = String.Empty

        Assert.False(condition:=TranslateNotificationMessageId(jsonDictionary:=data,
                                                               faultId:="9000",
                                                               message,
                                                               lookups))
        Assert.False(condition:=TranslateNotificationMessageId(jsonDictionary:=data,
                                                               faultId:="BC_SID_MAX_FILL_DROPS_QUESITION",
                                                               message,
                                                               lookups))
        Assert.Equal(expected:=String.Empty,
                     actual:=message)
    End Sub

    <Fact>
    Public Sub UnrepresentableFlexId_IsRejectedRatherThanRounded()
        Dim lookups As PersistentLookups = Me.CreateLookups()
        Dim testCode As Func(Of Object) =
                Function()
                    Return lookups.ErrorLookup(faultId:="1.00000000000000000000000000001")
                End Function
        Assert.Throws(Of FormatException)(testCode)
    End Sub

    <Fact>
    Public Sub UserMessages_ArePersistedAndBuiltInsTakePrecedence()
        Directory.CreateDirectory(path:=_folder)
        File.WriteAllText(path:=Path.Combine(_folder, "FlexErrors.json"),
                          contents:="{""1.0"":""old built-in"",""9.500"":""saved (sg)""}")
        Dim lookups As PersistentLookups = Me.CreateLookups()

        Assert.Contains(expectedSubstring:="Urgent low sensor glucose",
                        actualString:=lookups.ErrorLookup(faultId:="1.00").Message)
        Assert.Equal(expected:="saved (sg)",
                     actual:=lookups.ErrorLookup(faultId:="9.5").Message)
        Assert.Null([object]:=lookups.ErrorLookup(faultId:="9000"))
        Dim reloaded As PersistentLookups = Me.CreateLookups()
        Assert.Equal(expected:="saved (sg)",
                     actual:=reloaded.ErrorLookup(faultId:="9.5000").Message)
    End Sub

End Class
