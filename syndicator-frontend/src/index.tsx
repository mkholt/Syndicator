import React from 'react';
import ReactDOM from 'react-dom/client';
import './index.css';
import App from './App';
import reportWebVitals from './reportWebVitals';
import { Configuration, PublicClientApplication } from '@azure/msal-browser';
import { MsalProvider } from '@azure/msal-react';

const rootElm = document.getElementById('root')
if (rootElm) {

  const configuration: Configuration = {
    auth: {
      clientId: "f5eb546a-3850-4706-b83c-9c5dbb8efec6",
      authority: "https://login.microsoftonline.com/0e43fd9a-4ef0-44fd-80e6-d6de3b2f2b1b/",
    }
  }

  const pca = new PublicClientApplication(configuration)

  const root = ReactDOM.createRoot(rootElm);
  root.render(
    <React.StrictMode>
      <MsalProvider instance={pca}>
        <App />
      </MsalProvider>
    </React.StrictMode>
  );
}

// If you want to start measuring performance in your app, pass a function
// to log results (for example: reportWebVitals(console.log))
// or send to an analytics endpoint. Learn more: https://bit.ly/CRA-vitals
reportWebVitals();
