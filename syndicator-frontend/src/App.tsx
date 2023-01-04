import { InteractionRequiredAuthError, InteractionType } from '@azure/msal-browser';
import { SilentRequest } from '@azure/msal-browser/dist/request/SilentRequest';
import { AuthenticatedTemplate, UnauthenticatedTemplate, useAccount, useMsal, useMsalAuthentication } from '@azure/msal-react';
import React, { useEffect, useMemo } from 'react';

interface forecast {
    date: string
    temperatureC: string
    temperatureF: string
    summary: string
}

const App = (props: {}) => {
    //const displayName = App.name;

    const [forecasts, setForecasts] = React.useState<forecast[]>([])
    const [loading, setLoading] = React.useState(true)

    const scopes = useMemo(() => ["api://da9b08df-deb6-4670-9d89-609763af4b13/access_as_user"], [])

    const { login, error } = useMsalAuthentication(InteractionType.Silent, { scopes });

    useEffect(() => {
        if (error instanceof InteractionRequiredAuthError) {
            login(InteractionType.Redirect, { scopes });
        }
    }, [login, error, scopes]);
    
    const { accounts, instance } = useMsal();
    const account = useAccount(accounts[0] || {});

    useEffect(() => {
        (async () => {
            if (account) {
                const loginResponse = await instance.acquireTokenSilent({
                    scopes: scopes,
                    account: account
                })

                if (loginResponse) {
                    const response = await fetch('weatherforecast', {
                        headers: { Authorization: `Bearer ${loginResponse.accessToken}` }
                    });
                    const data = await response.json();
                    setForecasts(data)
                    setLoading(false)
                }
            }
        })()
    }, [account, instance, scopes])

    /*useEffect(() => {
        if (!isAuthenticated) return;

        (async () => {
            
        })()
    }, [isAuthenticated])*/

    let contents = loading
        ? <p><em>Loading... Please refresh once the ASP.NET backend has started. See <a href="https://aka.ms/jspsintegrationreact">https://aka.ms/jspsintegrationreact</a> for more details.</em></p>
        : renderForecastsTable(forecasts);

    return (
        <div>
            <h1 id="tabelLabel">Weather forecast</h1>
            <p>This component demonstrates fetching data from the server.</p>
            <AuthenticatedTemplate>
                <p>Signed in as: {accounts[0]?.username}</p>
            </AuthenticatedTemplate>
            <UnauthenticatedTemplate>
                <p>No users are signed in!</p>
            </UnauthenticatedTemplate>
            {contents}
        </div>
    );
}

export default App

function renderForecastsTable(forecasts: forecast[]) {
    return (
        <table className='table table-striped' aria-labelledby="tabelLabel">
            <thead>
                <tr>
                    <th>Date</th>
                    <th>Temp. (C)</th>
                    <th>Temp. (F)</th>
                    <th>Summary</th>
                </tr>
            </thead>
            <tbody>
                {forecasts.map(forecast =>
                    <tr key={forecast.date}>
                        <td>{forecast.date}</td>
                        <td>{forecast.temperatureC}</td>
                        <td>{forecast.temperatureF}</td>
                        <td>{forecast.summary}</td>
                    </tr>
                )}
            </tbody>
        </table>
    );
}