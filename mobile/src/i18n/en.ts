/** English UI text; the source every other language must match. */
export const en = {
  common: {
    cancel: 'Cancel',
    tryAgain: 'Try again',
    somethingWentWrong: 'Something went wrong.',
    cannotReachServer:
      'Cannot reach the server. Check your connection and the server URL in Settings.',
    familyMember: 'Family member',
    you: 'You',
    avatar: (name: string) => `${name} avatar`,
  },
  time: {
    unknown: 'unknown',
    justNow: 'just now',
    minutesAgo: (n: number) => `${n} min ago`,
    hoursAgo: (n: number) => `${n} h ago`,
    daysAgo: (n: number) => `${n} d ago`,
  },
  day: {
    today: 'Today',
    yesterday: 'Yesterday',
    previous: 'Previous day',
    next: 'Next day',
    choose: (day: string) => `${day}, choose a date`,
    previousMonth: 'Previous month',
    nextMonth: 'Next month',
    close: 'Close',
  },
  nav: {
    createAccount: 'Create account',
    forgotPassword: 'Forgot password',
    familyMap: 'Family map',
    map: 'Map',
    places: 'Places',
    settings: 'Settings',
    newPlace: 'New place',
    editPlace: 'Edit place',
  },
  login: {
    subtitle: 'Sign in to see your family on the map.',
    email: 'Email',
    password: 'Password',
    signIn: 'Sign in',
    createAccount: 'Create an account',
    forgotPassword: 'Forgot password?',
    invalidCredentials:
      'Incorrect email or password, or the account is temporarily locked.',
  },
  register: {
    hint: 'Use at least 12 characters with upper and lower case letters, a digit and a symbol.',
    confirmPassword: 'Confirm password',
    createAccount: 'Create account',
    failed: 'Registration failed.',
    passwordNeeds: (problems: string[]) =>
      `Password needs ${problems.join(', ')}.`,
    passwordsDoNotMatch: 'Passwords do not match.',
  },
  password: {
    minLength: 'at least 12 characters',
    lowercase: 'a lowercase letter',
    uppercase: 'an uppercase letter',
    digit: 'a digit',
    symbol: 'a symbol',
  },
  forgotPassword: {
    intro:
      'Ask a family member to tap your name on their FamilyNest map and choose "Reset password". They get a 6-digit code to pass on to you; it works for 1 hour.',
    code: 'Reset code',
    newPassword: 'New password',
    confirmPassword: 'Confirm new password',
    setPassword: 'Set new password',
    invalidCode: 'The code is wrong or has expired. Ask for a new one.',
  },
  familySetup: {
    title: 'Set up your family',
    newFamily: 'Start a new family',
    familyName: 'Family name',
    create: 'Create family',
    orJoin: 'Or join with an invitation',
    invitationCode: 'Invitation code',
    join: 'Join family',
    signOut: 'Sign out',
    invalidInvitation:
      'This invitation is invalid or has expired. Ask for a new one.',
  },
  map: {
    pausedSharing: (names: string[]) => `Paused sharing: ${names.join(', ')}`,
    followMe: 'Follow me',
    following: 'Following you',
    followLabel: 'Follow my location',
    markerLabel: (name: string, time: string, battery: number) =>
      `${name}, updated ${time}, battery ${battery}%`,
    closeSelection: 'Close',
  },
  member: {
    sharingPaused: 'Location sharing paused',
    battery: (percent: number) => `Battery ${percent}%`,
    lastUpdate: (time: string) => `Last update ${time}`,
    noLocation: 'No location shared yet',
    latestLocation: 'Latest location',
    lastOfDay: 'Last location of the day',
    timeline: 'Timeline',
    noHistory: 'No locations on this day.',
    accuracyAndBattery: (meters: number, battery: number) =>
      `±${meters} m · Battery ${battery}%`,
    resetPassword: 'Reset password',
    resetPasswordTitle: 'Reset password?',
    resetPasswordMessage: (name: string) =>
      `${name} gets a one-time code to set a new password under "Forgot password?" on the sign-in screen. Their current password keeps working until then; the new one signs them out on all devices.`,
    createCode: 'Create code',
    resetCodeTitle: 'Password reset code',
    resetCodeMessage: (code: string, until: string) =>
      `${code}\n\nPass it on. It works until ${until}.`,
    shareCode: 'Share',
    resetCodeShareText: (code: string) =>
      `Your FamilyNest password reset code: ${code}\nOn the sign-in screen tap "Forgot password?" and enter your email, this code and a new password. It works for 1 hour.`,
    tooManyCodes:
      'This member got the most reset codes allowed today. Try again tomorrow.',
  },
  places: {
    add: 'Add',
    empty:
      'Add places like home or school to get alerts when family members arrive or leave.',
    addPlace: 'Add a place',
    radius: (meters: number) => `${meters} m radius`,
  },
  placeEditor: {
    hintMovePin: 'Drag to move the map. Tap to move the pin.',
    hintPlacePin: 'Drag to move the map. Tap to place the pin.',
    pinLabel: 'Place location',
    name: 'Name',
    radius: 'Radius (meters)',
    meters: (meters: number) => `${meters} m`,
    save: 'Save place',
    delete: 'Delete place',
    deleteTitle: 'Delete place?',
    deleteMessage: (name: string | undefined) =>
      `Alerts for "${name ?? 'this place'}" will stop.`,
    deleteConfirm: 'Delete',
    nameInvalid: 'Name must be between 1 and 100 characters.',
    radiusInvalid: (max: number) =>
      `Radius must be a positive number of meters, up to ${max}.`,
    locationMissing: 'Tap the map to choose the place location.',
  },
  settings: {
    location: 'Location',
    shareLocation: 'Share my location',
    sharingOn: (family: string | undefined) =>
      `${family ?? 'Your family'} can see where you are.`,
    sharingOff: 'Your family sees that you paused sharing.',
    notifications: 'Notifications',
    familyAlerts: 'Family alerts',
    familyAlertsDescription:
      'Place arrivals and departures, low battery and SOS alerts.',
    allowNotifications:
      'Allow notifications for FamilyNest in your device settings.',
    family: 'Family',
    invite: 'Invite a family member',
    inviteMessage: (family: string | undefined, token: string) =>
      `Join "${family}" on FamilyNest with this invitation code (valid for 72 hours):\n\n${token}`,
    language: 'Language',
    server: 'Server',
    changeServerTitle: 'Change server?',
    changeServerMessage: (url: string) =>
      `You will be signed out and connect to ${url}.`,
    changeServerConfirm: 'Change',
    account: 'Account',
    changePassword: 'Change password',
    currentPassword: 'Current password',
    newPassword: 'New password',
    confirmPassword: 'Confirm new password',
    saveNewPassword: 'Save new password',
    wrongCurrentPassword:
      'The current password is wrong, or the account is temporarily locked.',
    passwordChanged: 'Password changed. Your other devices are signed out.',
    signOut: 'Sign out',
    signOutTitle: 'Sign out?',
    signOutMessage: 'Location sharing stops on this device.',
  },
  server: {
    label: 'Server',
    change: 'Change',
    url: 'Server URL',
    save: 'Save server',
    invalid: 'Enter a URL starting with http:// or https://',
  },
  permissions: {
    backgroundTitle: 'Allow FamilyNest to access your location all the time?',
    backgroundMessage:
      'FamilyNest shares your location with your family even when the app is closed, so they can see where you are and get place alerts. On the next screen, choose "Allow all the time".',
    notNow: 'Not now',
    continue: 'Continue',
  },
  alerts: {
    sosTitle: 'SOS alert',
    sosMessage: (name: string) => `${name} needs help.`,
  },
  notifications: {
    channelName: 'Family alerts',
    channelDescription:
      'Place arrivals and departures, low battery and SOS alerts',
    fallbackMessage: 'Family update',
    trackingTitle: 'FamilyNest',
    trackingText: 'Sharing your location with your family',
  },
};

export type Strings = typeof en;
