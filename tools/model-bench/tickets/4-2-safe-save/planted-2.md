Save writes a second time when a write throws IOException, so a save whose write stopped once returns normally instead of passing the exception on.
