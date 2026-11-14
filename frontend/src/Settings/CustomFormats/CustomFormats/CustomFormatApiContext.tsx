import React, { createContext, ReactNode, useContext } from 'react';

interface CustomFormatApiContextValue {
  apiRoot?: string;
  path: string;
}

const DEFAULT_CONTEXT: CustomFormatApiContextValue = {
  path: '/customformat',
};

const CustomFormatApiContext =
  createContext<CustomFormatApiContextValue>(DEFAULT_CONTEXT);

interface CustomFormatApiProviderProps extends CustomFormatApiContextValue {
  children: ReactNode;
}

export function CustomFormatApiProvider({
  apiRoot,
  path,
  children,
}: CustomFormatApiProviderProps) {
  return (
    <CustomFormatApiContext.Provider value={{ apiRoot, path }}>
      {children}
    </CustomFormatApiContext.Provider>
  );
}

export function useCustomFormatApiContext() {
  return useContext(CustomFormatApiContext);
}
