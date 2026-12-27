import {
  createRootRoute,
  createRoute,
  createRouter,
  Link,
  Outlet,
  redirect,
} from '@tanstack/react-router';
import { meQuery, queryClient } from './queries.js';
import Header from './components/Header.jsx';
import Home from './pages/Home.jsx';
import Post from './pages/Post.jsx';
import AuthPage from './pages/AuthPage.jsx';
import Dashboard from './pages/Dashboard.jsx';
import Editor from './pages/Editor.jsx';

const rootRoute = createRootRoute({
  component: () => (
    <>
      <Header />
      <main className="page">
        <Outlet />
      </main>
    </>
  ),
  notFoundComponent: () => (
    <p className="status">
      Page not found. <Link to="/">Go home</Link>
    </p>
  ),
});

const requireUser = async () => {
  const user = await queryClient.ensureQueryData(meQuery);
  if (!user) throw redirect({ to: '/login' });
};

const route = (path, component, options = {}) =>
  createRoute({ getParentRoute: () => rootRoute, path, component, ...options });

const routeTree = rootRoute.addChildren([
  route('/', Home),
  route('/posts/$postId', Post),
  route('/login', () => <AuthPage key="login" mode="login" />),
  route('/register', () => <AuthPage key="register" mode="register" />),
  route('/dashboard', Dashboard, { beforeLoad: requireUser }),
  route('/new', () => <Editor key="new" />, { beforeLoad: requireUser }),
  route('/edit/$postId', Editor, { beforeLoad: requireUser }),
]);

export const router = createRouter({ routeTree });
