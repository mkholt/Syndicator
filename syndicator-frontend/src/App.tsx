import { InteractionRequiredAuthError, InteractionType } from '@azure/msal-browser';
import { AuthenticatedTemplate, UnauthenticatedTemplate, useAccount, useMsal, useMsalAuthentication } from '@azure/msal-react';
import React, { useEffect, useMemo } from 'react';
import { Feed } from './models/feed';

const App = (props: {}) => {
    //const displayName = App.name;

    const [feeds, setFeeds] = React.useState<Feed[]>([])
    const [loading, setLoading] = React.useState(true)
    const [token, setToken] = React.useState<string>()
    const [sync, setSync] = React.useState<string>()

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
                    const response = await fetch('api/feeds', {
                        headers: { Authorization: `Bearer ${loginResponse.accessToken}` }
                    });
                    const data = await response.json();
                    setFeeds(data)
                    setLoading(false)
                    setToken(loginResponse.accessToken)
                }
            }
        })()
    }, [account, instance, scopes])

    const onUpdate = React.useCallback(async () => {
        const response = await fetch('api/sync', {
            method: 'PUT',
            headers: {
                Authorization: `Bearer ${token}`,
                'Content-Type': 'application/json'
            }
        });

        var data = await response.text()
        setSync(data);
    }, [token])

    let contents = loading
        ? <p><em>Loading...</em></p>
        : renderForecastsTable(feeds);

    return (
        <div>
            <h1 id="tabelLabel">Weather forecast</h1>
            <p>This component demonstrates fetching data from the server.</p>
            <AuthenticatedTemplate>
                <p>Signed in as: {accounts[0]?.username}</p>
                <button onClick={() => instance.logout()}>Logout</button>{` `}
                <button onClick={onUpdate}>Update feeds</button>
                <br/>
                <p>{token}</p>
                <p>{sync}</p>
            </AuthenticatedTemplate>
            <UnauthenticatedTemplate>
                <p>No users are signed in!</p>
            </UnauthenticatedTemplate>
            {contents}
        </div>
    );
}

export default App

function renderForecastsTable(feeds: Feed[]) {
    return (
        <table className='table table-striped' aria-labelledby="tabelLabel">
            <thead>
                <tr>
                    <th>Name</th>
                    <th>URL</th>
                    <th>Items</th>
                    <th>Tags</th>
                </tr>
            </thead>
            <tbody>
                {feeds.map(feed =>
                    <tr key={feed.id}>
                        <td>{feed.name}</td>
                        <td>{feed.url}</td>
                        <td>{feed.unreadCount} / {feed.itemCount}</td>
                        <td>{feed.tags?.join(", ")}</td>
                    </tr>
                )}
            </tbody>
        </table>
    );
}