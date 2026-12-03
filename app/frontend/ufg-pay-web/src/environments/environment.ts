interface RuntimeConfigWindow extends Window {
  __UFGPAY_CONFIG__?: {
    apiUrl?: string;
  };
}

function getBaseApiUrl(): string {
  if (typeof window !== 'undefined') {
    const runtimeUrl = (window as RuntimeConfigWindow).__UFGPAY_CONFIG__?.apiUrl?.trim();
    if (runtimeUrl) {
      return runtimeUrl.replace(/\/+$/, '');
    }

    if (window.location.hostname === 'localhost' || window.location.hostname === '127.0.0.1') {
      return 'http://localhost:5050';
    }
  }

  // Fallback para proxy reverso relativo (/api/v1/...) na mesma origem HTTPS
  return '';
}

export const environment = {
  production: true,
  apiUrl: getBaseApiUrl()
};
