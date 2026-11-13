import React, { createContext, ReactNode, useContext } from 'react';

export type DelayProfileDomain = 'series' | 'movie';

interface DelayProfileApiContextValue {
  apiRoot?: string;
  path: string;
  domain: DelayProfileDomain;
}

const DEFAULT_CONTEXT: DelayProfileApiContextValue = {
  path: '/delayprofile',
  domain: 'series',
};

const DelayProfileApiContext =
  createContext<DelayProfileApiContextValue>(DEFAULT_CONTEXT);

interface DelayProfileApiProviderProps extends DelayProfileApiContextValue {
  children: ReactNode;
}

export function DelayProfileApiProvider({
  apiRoot,
  path,
  domain,
  children,
}: DelayProfileApiProviderProps) {
  return (
    <DelayProfileApiContext.Provider value={{ apiRoot, path, domain }}>
      {children}
    </DelayProfileApiContext.Provider>
  );
}

export function useDelayProfileApiContext() {
  return useContext(DelayProfileApiContext);
}
