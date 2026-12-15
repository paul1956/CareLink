' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Net
Imports System.Net.Http
Imports System.Text.Json

''' <summary>
'''  Provides methods for discovering and retrieving configuration data
'''  for supported countries and regions.
''' </summary>
Public Module Discover

    ' Cached discovery root and associated region. Cached so we only fetch discovery JSON
    ' at startup or when the requested server region changes.
    Private s_cachedDiscovery As DiscoveryRoot = Nothing

    Private s_cachedDiscoveryRegion As ServerLocation
    Private s_haveCachedDiscovery As Boolean = False

    ''' <summary>
    '''  Retrieves the configuration JSON element for a specific country
    '''  from the provided JSON data.
    ''' </summary>
    ''' <param name="country">The country code to look up.</param>
    ''' <param name="serverRegion">The server region for which to retrieve configuration.</param>
    ''' <param name="discoveryElement">
    '''  The root JSON element containing supported countries and configuration data.
    ''' </param>
    ''' <returns>
    '''  The <see cref="JsonElement"/> representing the configuration for
    '''  the specified country.
    ''' </returns>
    ''' <exception cref="Exception">
    '''  Thrown if the country code is not supported or if the configuration
    '''  cannot be found.
    ''' </exception>
    Private Function GetConfigJson(country As String,
                                   serverRegion As ServerLocation,
                                   discoveryElement As JsonElement) As JsonElement
        Dim config As JsonElement
        Dim region As JsonElement

        Dim arrayEnumerator As JsonElement.ArrayEnumerator =
            discoveryElement.GetProperty(propertyName:="supportedCountries").EnumerateArray()

        For Each c As JsonElement In arrayEnumerator
            If serverRegion = ServerLocation.CLINICAL Then
                If c.TryGetProperty(propertyName:="CLINICAL", value:=region) Then
                    Exit For
                End If
            Else
                If c.TryGetProperty(propertyName:=country.ToUpper(), value:=region) Then
                    Exit For
                End If
            End If
        Next
        Dim message As String
        If region.IsEmpty Then
            message = $"ERROR: country code {country} is not supported"
            Throw New ApplicationException(message)
        End If
        LogMessage(message:=$"   region: {region.ElementToString()}",
                   verbose:=True)
        Dim countryInfo As CountryInfo
        Try
            countryInfo = region.FromJson(Of CountryInfo)()
        Catch ex As Exception
            Throw New ApplicationException(message:="Failed to parse country info from discovery data.")
        End Try
        For Each value As JsonElement In discoveryElement.GetProperty(propertyName:="CP").EnumerateArray()
            Try
                Dim cpInfo As CPEntry = Nothing
                Try
                    cpInfo = value.FromJson(Of CPEntry)()
                Catch ex As Exception
                    ' ignore here error will be handled outside the loop
                    Continue For
                End Try
                If countryInfo.Region = cpInfo.Region Then
                    config = value
                    Exit For
                End If
            Catch ex As Exception
                ' ignore here error will be handled outside the loop
                Stop
            End Try
        Next
        If config.IsEmpty Then
            message = $"ERROR: failed to get config base URLs for region {region.ElementToString()}"
            Throw New ApplicationException(message)
        End If
        Return config
    End Function

    ''' <summary>
    '''  Returns the discovery URL for the specified server region.
    ''' </summary>
    ''' <param name="serverRegion">
    '''  The server region for which to retrieve the discovery URL.
    ''' </param>
    ''' <returns>
    '''  A string representing the discovery URL for the specified server region.
    ''' </returns>
    Friend Function GetDiscoverUri(serverRegion As ServerLocation) As String
        Return If(serverRegion = ServerLocation.EU,
                  s_discoverUrl(key:="EU"),
                  s_discoverUrl(key:="US"))
    End Function

    ''' <summary>
    '''  Returns a cached DiscoveryRoot for the requested serverRegion. If the cache
    '''  is empty or for a different region, the discovery JSON will be fetched and
    '''  cached. This avoids re-fetching discovery data repeatedly.
    ''' </summary>
    ''' <param name="serverRegion">
    '''  The server region for which to retrieve the cached discovery data.
    ''' </param>
    ''' <returns>
    '''  A <see cref="DiscoveryRoot"/> containing the configuration data for the
    '''  specified server region.
    ''' </returns>
    Friend Async Function GetCachedDiscoveryAsync(serverRegion As ServerLocation) As Task(Of DiscoveryRoot)
        If s_haveCachedDiscovery AndAlso
            s_cachedDiscoveryRegion = serverRegion AndAlso
            s_cachedDiscovery IsNot Nothing Then

            Return s_cachedDiscovery
        End If

        Dim json As String =
            Await New HttpClient().GetStringAsync(requestUri:=GetDiscoverUri(serverRegion)).
                                   ConfigureAwaitFalse()

        Dim discovery As DiscoveryRoot
        Try
            discovery = json.FromJson(Of DiscoveryRoot)()
        Catch ex As Exception
            Throw New Exception(message:=$"Failed to parse discovery JSON: {ex.Message}")
        End Try

        If discovery Is Nothing Then
            Throw New Exception(message:="Discovery JSON was empty or invalid.")
        End If

        s_cachedDiscovery = discovery
        s_cachedDiscoveryRegion = serverRegion
        s_haveCachedDiscovery = True

        Return s_cachedDiscovery
    End Function

    ''' <summary>
    '''  Retrieves the configuration element for a given country using
    '''  the provided <see cref="HttpClient"/>.
    ''' </summary>
    ''' <param name="httpClient">
    '''  The <see cref="HttpClient"/> used to fetch configuration data.
    ''' </param>
    ''' <param name="discoveryUrl"></param>
    ''' <param name="country">
    '''  The country code to retrieve configuration for.
    ''' </param>
    ''' <param name="serverRegion">
    '''  The server region for which to retrieve configuration.
    ''' </param>
    ''' <returns>
    '''  A <see cref="JsonElement"/> containing the configuration for the
    '''  specified country, including a computed token URL.
    ''' </returns>
    ''' <exception cref="Exception">
    '''  Thrown if the country code is not supported or if configuration
    '''  data cannot be retrieved.
    ''' </exception>
    Public Async Function GetConfigAsync(httpClient As HttpClient,
                                         country As String,
                                         serverRegion As ServerLocation) As Task(Of JsonElement)
        Dim json As String =
            Await httpClient.GetStringAsync(requestUri:=GetDiscoverUri(serverRegion)).
                             ConfigureAwaitFalse()
        Dim discoveryElement As JsonElement
        Try
            discoveryElement = json.FromJson(Of JsonElement)()
        Catch ex As Exception
            Throw New ApplicationException(message:="Failed to parse discovery JSON.")
        End Try
        Dim configJson As JsonElement =
            GetConfigJson(country, serverRegion, discoveryElement)
        Dim config As ConfigRecord
        Try
            config = configJson.GetRawText().FromJson(Of ConfigRecord)()
        Catch ex As Exception
            Throw New ApplicationException(message:="Failed to parse config JSON.")
        End Try
        Dim requestUri As String =
            config.GetPropertyValue(propertyName:=config.UseSSOConfiguration)
        Dim resp As String =
            Await httpClient.GetStringAsync(requestUri) _
                            .ConfigureAwaitFalse()
        Dim ssoConfig As SsoConfig
        Try
            ssoConfig = resp.FromJson(Of SsoConfig)()
        Catch ex As Exception
            Throw New ApplicationException(message:="Failed to parse SSO configuration JSON.")
        End Try

        Dim hostname As String = ssoConfig.Server.Hostname
        Dim ssoBaseUrl As String =
            $"https://{hostname}:{ssoConfig.Server.Port}/{ssoConfig.Server.Prefix}"
        If ssoBaseUrl.EndsWith(value:="/"c) Then
            ssoBaseUrl = ssoBaseUrl.TrimEnd(trimChar:="/"c)
        End If
        Dim tokenPath As String
        Try
            tokenPath = ssoConfig.SystemEndpoints.TokenEndpointPath
        Catch
            tokenPath = String.Empty
        End Try
        If String.IsNullOrEmpty(value:=tokenPath) Then
            tokenPath = ssoConfig.OAuth.UserInfoEndpointPath
        End If
        Dim tokenUrl As String
        If String.IsNullOrEmpty(value:=tokenPath) Then
            tokenUrl = ssoBaseUrl
        ElseIf tokenPath.StartsWith(value:="/"c) Then
            tokenUrl = $"{ssoBaseUrl}{tokenPath}"
        Else
            tokenUrl = $"{ssoBaseUrl}/{tokenPath}"
        End If

        Dim mutableConfig As Dictionary(Of String, JsonElement)
        Try
            mutableConfig = configJson.GetRawText().FromJson(Of Dictionary(Of String, JsonElement))()
        Catch ex As Exception
            Const message As String = "Failed to parse mutable config JSON."
            Throw New ApplicationException(message)
        End Try

        ' Create a JsonElement for the token URL string and insert it into the mutable config
        Dim tokenElem As JsonElement
        Using doc As JsonDocument = JsonDocument.Parse(json:=tokenUrl.ToJson())
            tokenElem = doc.RootElement.Clone()
        End Using
        mutableConfig(key:="token_url") = tokenElem

        Dim mcJson As String
        Try
            mcJson = mutableConfig.ToJson()
        Catch ex As Exception
            Const message As String =
                "Failed to serialize mutable config to JSON."
            Throw New ApplicationException(message)
        End Try

        Dim outElem As JsonElement
        Try
            outElem = mcJson.FromJson(Of JsonElement)()
        Catch ex As Exception
            Const message As String =
                "Failed to parse mutable config to JsonElement."
            Throw New ApplicationException(message)
        End Try

        Return outElem
    End Function

    ''' <summary>
    '''  Downloads and decodes the discovery configuration data for a given country,
    '''  capturing the HTTP status code and any error messages.
    ''' </summary>
    ''' <param name="lastErrorMsg">
    '''  Output parameter to receive the last error message if any.
    ''' </param>
    ''' <param name="httpStatusCode">
    '''  Output parameter to receive the HTTP status code of the response.
    ''' </param>
    ''' <returns>
    '''  A <see cref="DiscoveryRecord"/> containing the configuration data
    '''  for the specified country, or <see langword="Nothing"/>
    '''  if an error occurs.
    ''' </returns>
    Public Async Function GetDiscoveryDataAsync(countryCode As String) As Task(Of DiscoveryRoot)
        Dim discoveryUrl As String = If(countryCode.EqualsNoCase("EU"),
                                        s_discoverUrl(key:="EU"),
                                        s_discoverUrl(key:="US"))
        Dim lastErrorMsg As String
        Dim httpStatusCode As HttpStatusCode = 0 ' Default value meaning no response received yet
        Try
            Using client As New HttpClient()
                Using response As HttpResponseMessage =
                    Await client.GetAsync(requestUri:=discoveryUrl).ConfigureAwaitFalse()

                    httpStatusCode = response.StatusCode

                    ' Use centralized response inspection to ensure common statuses are surfaced.
                    Try
                        Await response.ThrowIfFailureAsync().ConfigureAwaitFalse()
                    Catch uaEx As UnauthorizedAccessException
                        lastErrorMsg = $"Unauthorized access when fetching discovery data: {uaEx.Message}"
                        LogMessage(message:=lastErrorMsg, verbose:=True)
                        Return New DiscoveryRoot With {
                            .httpStatusCode = httpStatusCode,
                            .lastErrorMsg = lastErrorMsg}
                    Catch argEx As ArgumentException
                        lastErrorMsg = $"Bad request fetching discovery data: {argEx.Message}"
                        LogMessage(message:=lastErrorMsg, verbose:=True)
                        Return New DiscoveryRoot With {
                            .httpStatusCode = httpStatusCode,
                            .lastErrorMsg = lastErrorMsg}
                    Catch httpEx As HttpRequestException
                        lastErrorMsg = $"HTTP request failed: {httpEx.Message}"
                        LogMessage(message:=lastErrorMsg, verbose:=True)
                        Return New DiscoveryRoot With {
                            .httpStatusCode = httpStatusCode,
                            .lastErrorMsg = lastErrorMsg}
                    End Try

                    Dim result As DiscoveryRoot
                    Try
                        Dim json As String =
                            Await response.Content.
                                           ReadAsStringAsync().
                                           ConfigureAwaitFalse()
                        Dim dr As DiscoveryRoot = Nothing
                        Try
                            dr = json.FromJson(Of DiscoveryRoot)()
                        Catch ex As Exception
                            Stop
                            Const message As String = "Failed to parse discovery response."
                            Throw New ApplicationException(message)
                        End Try
                        result = dr
                    Catch ex As Exception
                        Stop
                        Throw
                    End Try
                    result.lastErrorMsg = String.Empty
                    result.httpStatusCode = httpStatusCode
                    Return result
                End Using
            End Using
        Catch ex As AggregateException
            ' AggregateException is common for .Result on async methods when faulted
            Dim messages As New List(Of String)

            If ex.InnerExceptions.Count = 1 Then
                lastErrorMsg = ex.InnerExceptions(index:=0).Message
                If lastErrorMsg.Contains(value:="No such host is known") Then
                    httpStatusCode = HttpStatusCode.NotFound
                End If
            Else
                For Each innerEx As Exception In ex.InnerExceptions
                    messages.Add(item:=innerEx.Message)
                Next
                lastErrorMsg =
                    $"Multiple errors: {String.Join(separator:="; ", values:=messages)}"
            End If
            LogMessage(message:=lastErrorMsg, verbose:=True)
        Catch ex As HttpRequestException
            lastErrorMsg = $"HTTP request error: {ex.Message}"
            LogMessage(message:=lastErrorMsg, verbose:=True)
        Catch ex As TaskCanceledException
            lastErrorMsg = "The request timed out."
            LogMessage(message:=lastErrorMsg, verbose:=True)
        Catch ex As JsonException
            lastErrorMsg = $"JSON deserialization error: {ex.Message}"
            LogMessage(message:=lastErrorMsg, verbose:=True)
        Catch ex As Exception
            lastErrorMsg = $"Unexpected error: {ex.Message}"
            LogMessage(message:=lastErrorMsg, verbose:=True)
            Stop
        End Try

        Return New DiscoveryRoot With {
            .lastErrorMsg = lastErrorMsg,
            .httpStatusCode = httpStatusCode}
    End Function

End Module
