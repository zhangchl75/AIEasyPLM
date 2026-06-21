type Result = { success: boolean; data: Array<any>; };

// Return empty — all menus are handled by static routes in router/modules/*.ts
export const getAsyncRoutes = () => {
  return Promise.resolve({ success: true, data: [] } as Result);
};
