import { Injectable, inject } from '@angular/core';
import { DeviceService } from '../../../core/platform/device.service';

/* Minimal typings for the Google Identity Services and Facebook JS SDKs. */
interface GoogleId {
  initialize(config: { client_id: string; callback: (r: { credential: string }) => void; ux_mode?: string }): void;
  renderButton(el: HTMLElement, options: Record<string, unknown>): void;
}
interface FacebookSdk {
  init(config: { appId: string; version: string; cookie?: boolean; xfbml?: boolean }): void;
  login(cb: (r: { authResponse?: { accessToken: string } }) => void, options?: { scope: string }): void;
}
declare global {
  interface Window {
    google?: { accounts: { id: GoogleId } };
    FB?: FacebookSdk;
    fbAsyncInit?: () => void;
  }
}

/**
 * Web sign-in with Google / Facebook. The provider's SDK returns a token in the browser; the API verifies it with the
 * provider and signs the user in (see AuthController.External). In the Android app these buttons are hidden until a
 * native sign-in plugin is added, because the web SDKs do not run inside the WebView.
 */
@Injectable({ providedIn: 'root' })
export class SocialLoginService {
  private readonly device = inject(DeviceService);
  private scripts = new Map<string, Promise<void>>();

  get supported(): boolean {
    return !this.device.isNative;
  }

  async renderGoogleButton(el: HTMLElement, clientId: string, onToken: (idToken: string) => void): Promise<void> {
    await this.load('https://accounts.google.com/gsi/client');
    const id = window.google?.accounts.id;
    if (!id) throw new Error('Google sign-in is unavailable');
    id.initialize({ client_id: clientId, callback: (r) => onToken(r.credential) });
    id.renderButton(el, { theme: 'outline', size: 'large', shape: 'pill', text: 'continue_with', width: el.clientWidth || 320 });
  }

  async facebookLogin(appId: string): Promise<string> {
    if (!window.FB) {
      await new Promise<void>((resolve, reject) => {
        window.fbAsyncInit = () => {
          window.FB!.init({ appId, version: 'v19.0', cookie: false, xfbml: false });
          resolve();
        };
        this.load('https://connect.facebook.net/en_US/sdk.js').catch(reject);
      });
    }
    return new Promise((resolve, reject) =>
      window.FB!.login((r) => (r.authResponse ? resolve(r.authResponse.accessToken) : reject(new Error('cancelled'))), {
        scope: 'public_profile,email',
      }),
    );
  }

  private load(src: string): Promise<void> {
    let p = this.scripts.get(src);
    if (!p) {
      p = new Promise<void>((resolve, reject) => {
        const s = document.createElement('script');
        s.src = src;
        s.async = true;
        s.defer = true;
        s.onload = () => resolve();
        s.onerror = () => reject(new Error(`Failed to load ${src}`));
        document.head.appendChild(s);
      });
      this.scripts.set(src, p);
    }
    return p;
  }
}
