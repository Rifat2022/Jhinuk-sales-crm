import { externalUrl, sourceIcon, whatsAppLink } from './crm.models';

describe('crm model helpers', () => {
  it('builds WhatsApp links for Bangladeshi numbers', () => {
    expect(whatsAppLink('01711-223344')).toBe('https://wa.me/8801711223344');
    expect(whatsAppLink('+8801711223344')).toBe('https://wa.me/8801711223344');
    expect(whatsAppLink(null)).toBeNull();
  });

  it('adds a scheme to bare links', () => {
    expect(externalUrl('facebook.com/page')).toBe('https://facebook.com/page');
    expect(externalUrl('http://x.com')).toBe('http://x.com');
  });

  it('maps source icons to PrimeIcons classes', () => {
    expect(sourceIcon('pi pi-facebook')).toBe('pi pi-facebook');
    expect(sourceIcon('instagram')).toBe('pi pi-instagram');
    expect(sourceIcon(null)).toBe('pi pi-globe');
  });
});
