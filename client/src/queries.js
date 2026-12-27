import { QueryClient, queryOptions, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from './api.js';

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      // Retrying a 4xx gives the same answer
      retry: (count, error) => !(error.status < 500) && count < 2,
    },
  },
});

export const meQuery = queryOptions({
  queryKey: ['me'],
  queryFn: async () => (await api('/auth/me')).user,
});

export const postsQuery = queryOptions({
  queryKey: ['posts', 'public'],
  queryFn: async () => (await api('/posts')).posts,
});

export const myPostsQuery = queryOptions({
  queryKey: ['posts', 'mine'],
  queryFn: async () => (await api('/posts/mine')).posts,
});

export const postQuery = (id) =>
  queryOptions({
    queryKey: ['posts', 'detail', String(id)],
    queryFn: async () => (await api(`/posts/${id}`)).post,
  });

function usePostMutation(mutationFn) {
  const client = useQueryClient();
  return useMutation({
    mutationFn,
    onSuccess: () => client.invalidateQueries({ queryKey: ['posts'] }),
  });
}

export const useSavePost = (id) =>
  usePostMutation((values) =>
    api(id ? `/posts/${id}` : '/posts', { method: id ? 'PUT' : 'POST', body: values }),
  );

export const useToggleVisibility = () =>
  usePostMutation(({ id, isPublished }) =>
    api(`/posts/${id}/visibility`, { method: 'PATCH', body: { isPublished } }),
  );

export const useDeletePost = () => usePostMutation((id) => api(`/posts/${id}`, { method: 'DELETE' }));
