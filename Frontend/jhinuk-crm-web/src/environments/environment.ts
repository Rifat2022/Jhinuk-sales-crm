/** Development: the dev server proxies /api to the local API, so the web app uses relative URLs. */
export const environment = {
  production: false,
  /** Base URL for the browser. Empty = same origin (proxy / reverse proxy). */
  apiBaseUrl: '',
  /** Base URL used inside the Capacitor app (the emulator reaches the host machine at 10.0.2.2). */
  nativeApiBaseUrl: 'http://10.0.2.2:5090',
  googleClientId: '',
};
