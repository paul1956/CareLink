' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.Json
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class FileUtilitiesTests

    <Fact>
    Public Sub DeserializeJsonElementFromString_ValidJson_ReturnsElement()
        Dim jsonPath As String = Path.Combine(AppContext.BaseDirectory, "TestData", "simple_object.json")
        Dim json As String = File.ReadAllText(path:=jsonPath)
        Dim elem As JsonElement
        Try
            elem = json.FromJson(Of JsonElement)()
        Catch ex As JsonException
            elem = Nothing
        End Try
        elem.ValueKind.Should().Be(expected:=JsonValueKind.Object)
        elem.GetProperty(propertyName:="a").GetInt32().Should().Be(expected:=1)
        elem.GetProperty(propertyName:="b").GetString().Should().Be(expected:="text")
    End Sub

    <Fact>
    Public Sub IsFileOlderThan_AndDeviceSettingsRefresh_UseStrictAgeBoundary()
        Dim filePath As String = Path.GetTempFileName()
        Try
            Dim lastWrite As New Date(year:=2025,
                                      month:=1,
                                      day:=15,
                                      hour:=12,
                                      minute:=0,
                                      second:=0)
            File.SetLastWriteTime(path:=filePath, lastWriteTime:=lastWrite)
            lastWrite = File.GetLastWriteTime(path:=filePath)
            Dim cutoff As Date = lastWrite.AddDays(value:=30)

            IsFileOlderThan(path:=filePath,
                            days:=30,
                            referenceDate:=cutoff).Should().BeFalse()
            DeviceSettingsReportNeedsRefresh(path:=filePath,
                                             now:=cutoff).Should().BeFalse()
            IsFileOlderThan(path:=filePath,
                            days:=30,
                            referenceDate:=cutoff.AddSeconds(value:=1)).Should().BeTrue()
            DeviceSettingsReportNeedsRefresh(path:=filePath,
                                             now:=cutoff.AddSeconds(value:=1)).Should().BeTrue()
            IsFileOlderThan(path:=filePath,
                            days:=30,
                            referenceDate:=cutoff.AddSeconds(value:=-1)).Should().BeFalse()
        Finally
            File.Delete(path:=filePath)
        End Try
    End Sub

    <Fact>
    Public Sub IsFileOlderThan_MissingFileThrows_AndMissingReportNeedsRefresh()
        Dim filePath As String = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdf")
        Dim act As Action = Sub() IsFileOlderThan(path:=filePath, days:=30, referenceDate:=Date.Now)

        act.Should().Throw(Of FileNotFoundException)()
        DeviceSettingsReportNeedsRefresh(path:=filePath).Should().BeTrue()
    End Sub

    <Fact>
    Public Sub IsFileOlderThan_RejectsNegativeDays()
        Dim act As Action = Sub() IsFileOlderThan(path:="unused", days:=-1, referenceDate:=Date.Now)

        act.Should().Throw(Of ArgumentOutOfRangeException)().WithParameterName("days")
    End Sub

    <Fact>
    Public Sub ReadJsonElementFromFile_ValidFile_ReturnsElement()
        Dim temp As String = Path.GetTempFileName()
        Try
            Dim xTruePath As String = Path.Combine(AppContext.BaseDirectory, "TestData", "x_true.json")
            File.WriteAllText(path:=temp, contents:=File.ReadAllText(path:=xTruePath))
            Dim elem As JsonElement = ReadJsonElementFromFile(path:=temp)
            elem.ValueKind.Should().Be(expected:=JsonValueKind.Object)
            elem.GetProperty(propertyName:="x").GetBoolean().Should().BeTrue()
        Finally
            If File.Exists(path:=temp) Then
                File.Delete(path:=temp)
            End If
        End Try
    End Sub

    <Fact>
    Public Sub ReadTokenFile_StaleToken_ReturnsNothing()
        Dim temp As String = Path.GetTempFileName()
        Dim tokenPath As String = Path.Combine(AppContext.BaseDirectory, "TestData", "token_basic.json")
        Try
            File.WriteAllText(path:=temp, contents:=File.ReadAllText(path:=tokenPath))
            File.SetLastWriteTimeUtc(path:=temp, lastWriteTimeUtc:=Date.UtcNow.AddDays(value:=-8))

            Dim elem As JsonElement = ReadTokenFile(tokenBaseFileName:=temp)

            elem.ValueKind.Should().Be(expected:=JsonValueKind.Undefined)
        Finally
            If File.Exists(path:=temp) Then
                File.Delete(path:=temp)
            End If
        End Try
    End Sub

    <Fact>
    Public Sub ReadTokenFileAndDataFile_ValidToken_ReturnsValues()
        Dim temp As String = Path.GetTempFileName()
        Dim tokenPath As String = Path.Combine(AppContext.BaseDirectory, "TestData", "token_basic.json")
        Dim json As String = File.ReadAllText(path:=tokenPath)
        Try
            File.WriteAllText(path:=temp, contents:=json)
            Dim elem As JsonElement = ReadTokenFile(tokenBaseFileName:=temp)
            elem.ValueKind.Should().Be(expected:=JsonValueKind.Object)
            elem.GetProperty(propertyName:="access_token").GetString().Should().Be("a")

            Dim tokenData As TokenData = ReadTokenDataFile(tokenBaseFileName:=temp)
            tokenData.Should().NotBeNull()
            tokenData.AccessToken.Should().Be(expected:="a")
            tokenData.RefreshToken.Should().Be(expected:="r")
            tokenData.Scope.Should().Be(expected:="s")
            tokenData.ClientId.Should().Be(expected:="c")
        Finally
            If File.Exists(path:=temp) Then
                File.Delete(path:=temp)
            End If
        End Try
    End Sub

End Class
