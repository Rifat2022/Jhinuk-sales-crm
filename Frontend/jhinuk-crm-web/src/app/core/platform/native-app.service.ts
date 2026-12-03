import { Injectable, inject } from '@angular/core';
import { Location } from '@angular/common';
import { App } from '@capacitor/app';
import { SplashScreen } from '@capacitor/splash-screen';
import { StatusBar, Style } from '@capacitor/status-bar';
import { DeviceService } from './device.service';

/** Android/iOS integration: status bar colour, splash screen and the hardware back button. */
@Injectable({ providedIn: 'root' })
export class NativeAppService {
  private readonly device = inject(DeviceService);
  private readonly location = inject(Location);

  init(): void {
    if (!this.device.isNative) return;
    void StatusBar.setBackgroundColor({ color: '#0f766e' }).catch(() => undefined);
    void StatusBar.setStyle({ style: Style.Dark }).catch(() => undefined);
    void SplashScreen.hide().catch(() => undefined);
    void App.addListener('backButton', ({ canGoBack }) => {
      if (canGoBack && window.history.length > 1) this.location.back();
      else void App.minimizeApp();
    });
  }
}
