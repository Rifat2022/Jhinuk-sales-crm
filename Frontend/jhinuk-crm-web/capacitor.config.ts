import type { CapacitorConfig } from '@capacitor/cli';

/**
 * Android/iOS shell for the CRM. The app is the production Angular build (client-side rendered) and talks to the
 * API at environment.nativeApiBaseUrl; the refresh token is kept in app-private Preferences storage.
 */
const config: CapacitorConfig = {
  appId: 'com.jhinuk.crm',
  appName: 'Jhinuk CRM',
  webDir: 'dist/jhinuk-crm-web/browser',
  android: {
    // Allows http:// API calls to a local dev machine (10.0.2.2) from the emulator. Use https in production.
    allowMixedContent: true,
  },
  server: {
    androidScheme: 'https',
  },
  plugins: {
    SplashScreen: { launchShowDuration: 800, backgroundColor: '#0f766e', showSpinner: false },
    StatusBar: { backgroundColor: '#0f766e', style: 'DARK' },
  },
};

export default config;
