import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate } from '@tanstack/react-router';
import { api } from '../api.js';
import { meQuery } from '../queries.js';

const linkProps = {
  className: 'header__link',
  activeProps: { className: 'header__link header__link--active' },
};

export default function Header() {
  const { data: user } = useQuery(meQuery);
  const client = useQueryClient();
  const navigate = useNavigate();
  const logout = useMutation({
    mutationFn: () => api('/auth/logout', { method: 'POST' }),
    onSuccess: async () => {
      await navigate({ to: '/' });
      client.setQueryData(meQuery.queryKey, null);
      // Drop cached hidden posts
      await client.resetQueries({ queryKey: ['posts'] });
    },
  });

  return (
    <header className="header">
      <Link to="/" className="header__brand">Blog</Link>
      <nav className="header__nav">
        {user ? (
          <>
            <Link to="/dashboard" {...linkProps}>My posts</Link>
            <Link to="/new" {...linkProps}>Write</Link>
            <button className="button button--ghost" onClick={() => logout.mutate()} disabled={logout.isPending}>
              Log out
            </button>
          </>
        ) : (
          <>
            <Link to="/login" {...linkProps}>Log in</Link>
            <Link to="/register" {...linkProps}>Register</Link>
          </>
        )}
      </nav>
    </header>
  );
}
