import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { api } from '../api.js';
import { meQuery } from '../queries.js';

export default function AuthPage({ mode }) {
  const isRegister = mode === 'register';
  const client = useQueryClient();
  const navigate = useNavigate();
  const submit = useMutation({
    mutationFn: (body) => api(`/auth/${mode}`, { method: 'POST', body }),
    onSuccess: async ({ user }) => {
      client.removeQueries({ queryKey: ['posts'] });
      client.setQueryData(meQuery.queryKey, user);
      await navigate({ to: '/dashboard' });
    },
  });

  const onSubmit = (event) => {
    event.preventDefault();
    submit.mutate(Object.fromEntries(new FormData(event.currentTarget)));
  };

  return (
    <form className="form" onSubmit={onSubmit}>
      <h1 className="page__title">{isRegister ? 'Create account' : 'Log in'}</h1>
      {isRegister && (
        <label className="form__field">
          <span className="form__label">Name</span>
          <input className="form__input" name="name" maxLength={80} autoComplete="name" required />
        </label>
      )}
      <label className="form__field">
        <span className="form__label">Email</span>
        <input className="form__input" name="email" type="email" autoComplete="email" required />
      </label>
      <label className="form__field">
        <span className="form__label">Password</span>
        <input
          className="form__input"
          name="password"
          type="password"
          minLength={isRegister ? 8 : undefined}
          autoComplete={isRegister ? 'new-password' : 'current-password'}
          required
        />
      </label>
      {submit.error && <p className="form__error" role="alert">{submit.error.message}</p>}
      <button className="button" disabled={submit.isPending}>{isRegister ? 'Register' : 'Log in'}</button>
    </form>
  );
}
