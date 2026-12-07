import React, { createContext, ReactNode, useContext } from 'react';

export type QualityProfileDomain = 'series' | 'movie';

interface QualityProfileApiContextValue {
  apiRoot?: string;
  path: string;
  domain: QualityProfileDomain;
}

const DEFAULT_CONTEXT: QualityProfileApiContextValue = {
  path: '/qualityprofile',
  domain: 'series',
};

const QualityProfileApiContext =
  createContext<QualityProfileApiContextValue>(DEFAULT_CONTEXT);

interface QualityProfileApiProviderProps extends QualityProfileApiContextValue {
  children: ReactNode;
}

export function QualityProfileApiProvider({
  apiRoot,
  path,
  domain,
  children,
}: QualityProfileApiProviderProps) {
  return (
    <QualityProfileApiContext.Provider value={{ apiRoot, path, domain }}>
      {children}
    </QualityProfileApiContext.Provider>
  );
}

export function useQualityProfileApiContext() {
  return useContext(QualityProfileApiContext);
}
